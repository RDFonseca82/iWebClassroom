using System.Reflection;
using System.Security.Cryptography;
using System.Net.Http.Json;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using System.ComponentModel;
using MessageBox = System.Windows.MessageBox;
using IWebClassroom.Agent.Configuration;
using IWebClassroom.Agent.Localization;
using IWebClassroom.Agent.Services;
using IWebClassroom.Contracts;
using Microsoft.Web.WebView2.Core;

namespace IWebClassroom.Agent;

public partial class MainWindow : Window
{
    private readonly AgentSettingsStore _settingsStore = new();
    private readonly EnrollmentClient _enrollmentClient = new();
    private readonly ServerTrustBootstrapper _trustBootstrapper = new();
    private readonly RoomJoinClient _roomJoinClient = new();
    private readonly ClassroomConnection _connection = new();
    private readonly ApplicationCatalog _applications = new();
    private readonly ScreenCaptureService _screenCapture = new();
    private readonly ScreenCaptureService _studentCapture = new();
    private readonly ScreenCaptureService _thumbnailCapture = new();
    private readonly UpdateService _updates = new();
    private readonly AgentLogStore _logs = AgentLogStore.Current;
    private readonly AgentUsageStore _usage = new();
    private readonly DispatcherTimer _profileTimer = new() { Interval = TimeSpan.FromSeconds(30) };
    private readonly DispatcherTimer _logUploadTimer = new() { Interval = TimeSpan.FromMinutes(5) };
    private readonly DispatcherTimer _usageTimer = new() { Interval = TimeSpan.FromMinutes(1) };
    private readonly DispatcherTimer _screenDisplayTimeout = new() { Interval = TimeSpan.FromSeconds(12) };
    private readonly SemaphoreSlim _teacherConsoleInitialization = new(1, 1);
    private readonly SemaphoreSlim _connectionAttempt = new(1, 1);
    private AgentSettings _settings = AgentSettings.Empty;
    private AgentSettings _connectionSettings = AgentSettings.Empty;
    private LessonSessionSummary? _activeLesson;
    private string _activeStudentName = string.Empty;
    private IReadOnlyCollection<LessonDocumentSummary> _lessonDocuments = [];
    private readonly HashSet<Guid> _knownTeacherDocumentIds = [];
    private ScreenDisplayWindow? _screenWindow;
    private readonly List<BlackoutWindow> _blackoutWindows = [];
    private MediaDisplayWindow? _mediaWindow;
    private string? _mediaPath;
    private readonly object _mediaTransferGate = new();
    private CancellationTokenSource? _mediaTransferCts;
    private IReadOnlyCollection<Guid> _shareViewers = [];
    private int _screenFramePending;
    private bool _closing;
    private bool _disposed;
    private bool _busy;
    private bool _profileIsAssigned;
    private bool _teacherConsoleHandlersAttached;
    private CoreWebView2Environment? _teacherConsoleEnvironment;
    private string? _teacherConsoleServer;
    private DateTimeOffset _lastProfileWarningUtc = DateTimeOffset.MinValue;
    private DateTimeOffset _lastConnectionErrorUtc = DateTimeOffset.MinValue;
    private int _consecutiveConnectionFailures;
    private int _consecutiveProfileFailures;
    private int _consecutiveLessonReconnectFailures;

    public MainWindow()
    {
        InitializeComponent();
        VersionText.Text = $"v{Assembly.GetExecutingAssembly().GetName().Version}";
        _connection.CommandReceived += HandleCommandAsync;
        _connection.ScreenFrameReceived += HandleScreenFrame;
        _connection.ScreenStopped += HandleScreenStopped;
        _connection.LessonEnded += lessonId => Dispatcher.BeginInvoke(() => _ = LeaveActiveLessonAsync(lessonId));
        _connection.DocumentsChanged += lessonId => Dispatcher.BeginInvoke(() =>
        {
            if (_activeLesson?.LessonId == lessonId)
            {
                _ = RefreshLessonDocumentsAsync(notifyNew: true);
            }
        });
        _connection.StateChanged += state => Dispatcher.Invoke(() =>
        {
            StatusText.Text = state;
            if (!_connection.IsConnected)
            {
                CloseScreenDisplay();
            }
            UpdateActiveLessonConnectionState();
            UpdateConnectionControls();
            UpdateRolePanels();
        });
        _screenDisplayTimeout.Tick += (_, _) => CloseScreenDisplay();
        _profileTimer.Tick += async (_, _) => await MaintainConnectionAsync();
        _logUploadTimer.Tick += async (_, _) => await UploadBackgroundDataAsync();
        _usageTimer.Tick += async (_, _) => await RecordUsageMinuteAsync();
    }

    internal async Task StartAsync()
    {
        _settings = await _settingsStore.LoadAsync();
        _connectionSettings = _settings;
        try
        {
            await _usage.RecordStartAsync();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            _logs.Warning("Usage", "The agent start statistic could not be persisted.", exception, "usage_start_failed");
        }
        _logs.Information("Configuration", "Agent settings loaded.", "settings_loaded");
        ApplySettingsToForm();
        if (_settings.AgentId != Guid.Empty && !string.IsNullOrWhiteSpace(_settings.AgentToken))
        {
            await ConnectAsync(reenroll: false);
        }
        else
        {
            await ConnectAsync(reenroll: true);
        }
        _profileTimer.Start();
        _logUploadTimer.Start();
        _usageTimer.Start();
    }

    private void ApplySettingsToForm()
    {
        ServerUrlText.Text = _settings.ServerUrl;
        DisplayNameText.Text = string.IsNullOrWhiteSpace(_settings.DisplayName)
            ? Environment.MachineName
            : _settings.DisplayName;
        ClassroomText.Text = _settings.ClassroomId;
        RoleCombo.SelectedIndex = _settings.Role == AgentRole.Teacher ? 1 : 0;
        SharedComputerCheck.IsChecked = _settings.IsShared;
        UpdateAssignmentMode();
        AssignmentText.Text = string.Equals(_settings.ClassroomId, "PENDENTE", StringComparison.OrdinalIgnoreCase)
            ? AgentStrings.PendingAssignment
            : _settings.IsShared
                ? AgentStrings.SharedComputer
                : $"{(_settings.Role == AgentRole.Teacher ? AgentStrings.Teacher : AgentStrings.Student)} · {_settings.ClassroomId}";
        IdentityText.Text = _settings.AgentId == Guid.Empty ? AgentStrings.NotEnrolled : _settings.AgentId.ToString();
        UpdateConnectionControls();
        UpdateRolePanels();
    }

    private async void ConnectButton_Click(object sender, RoutedEventArgs e) => await ConnectAsync(reenroll: false);

    private bool SettingsChanged()
    {
        return !string.Equals(_settings.ServerUrl.TrimEnd('/'), ServerUrlText.Text.Trim().TrimEnd('/'), StringComparison.OrdinalIgnoreCase);
    }

    private async Task ConnectAsync(bool reenroll)
    {
        if (!await _connectionAttempt.WaitAsync(0))
        {
            return;
        }

        SetBusy(true, AgentStrings.Connecting);
        try
        {
            if (!Uri.TryCreate(ServerUrlText.Text.Trim(), UriKind.Absolute, out var serverUri) ||
                (serverUri.Scheme != Uri.UriSchemeHttps && serverUri.Scheme != Uri.UriSchemeHttp))
            {
                throw new InvalidOperationException(AgentStrings.InvalidServer);
            }

            if (_settings.AgentId == Guid.Empty || string.IsNullOrWhiteSpace(_settings.AgentToken))
            {
                _settings = await _enrollmentClient.EnrollAsync(
                    serverUri,
                    string.Empty,
                    Environment.MachineName,
                    AgentRole.Student,
                    "PENDENTE",
                    false,
                    _settings.SchoolIdentifier ?? InstallerPreferences.SchoolIdentifier(),
                    _settings.IsCloud || InstallerPreferences.IsCloud(),
                    CancellationToken.None);
                await _settingsStore.SaveAsync(_settings);
                ApplySettingsToForm();
            }
            else
            {
                var secureServer = await _trustBootstrapper.EnsureTrustedAsync(
                    serverUri, CancellationToken.None);
                if (!string.Equals(_settings.ServerUrl.TrimEnd('/'), secureServer.ToString().TrimEnd('/'), StringComparison.OrdinalIgnoreCase))
                {
                    _settings = _settings with { ServerUrl = secureServer.ToString().TrimEnd('/') };
                    await _settingsStore.SaveAsync(_settings);
                    ApplySettingsToForm();
                }
            }

            _connectionSettings = _settings;
            await _connection.ConnectAsync(_connectionSettings, CancellationToken.None);
            try
            {
                await _enrollmentClient.UpdateCapabilitiesAsync(_settings, CancellationToken.None);
            }
            catch (Exception capabilityError)
            {
                _logs.Warning("Capabilities", "Display information could not be sent to the server.", capabilityError, "capabilities_failed");
            }
            await RefreshProfileAsync();
            await RefreshActiveLessonAsync();
            StatusText.Text = AgentStrings.Connected;
            ShareButton.IsEnabled = _settings.Role == AgentRole.Teacher;
            UpdateSharedLessonPanels();
            _logs.Information("Connection", $"Connected to {_settings.ServerUrl}.", "server_connected");
            if (_consecutiveConnectionFailures > 0)
            {
                _logs.Information(
                    "Connection",
                    $"Connection to the local server recovered after {_consecutiveConnectionFailures} failed attempts.",
                    "server_connection_recovered");
                _consecutiveConnectionFailures = 0;
            }
            _ = UploadBackgroundDataAsync();
            _ = CheckForUpdatesAsync();
        }
        catch (Exception exception)
        {
            _consecutiveConnectionFailures++;
            var now = DateTimeOffset.UtcNow;
            if (_consecutiveConnectionFailures >= 3 &&
                now - _lastConnectionErrorUtc >= TimeSpan.FromMinutes(10))
            {
                _lastConnectionErrorUtc = now;
                _logs.Error(
                    "Connection",
                    $"The agent could not connect to the local server after {_consecutiveConnectionFailures} attempts.",
                    exception,
                    "server_connection_failed");
            }
            else
            {
                _logs.Information(
                    "Connection",
                    $"The local server is temporarily unavailable; reconnect attempt {_consecutiveConnectionFailures} will be retried automatically.",
                    exception,
                    "server_connection_retry");
            }
            StatusText.Text = AgentStrings.ConnectionError;
            if (_consecutiveConnectionFailures == 1 && IsVisible)
            {
                MessageBox.Show(this, exception.Message, AgentStrings.AppTitle, MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }
        finally
        {
            SetBusy(false, string.Empty);
            _connectionAttempt.Release();
        }
    }

    private async Task MaintainConnectionAsync()
    {
        if (_closing)
        {
            return;
        }

        if (_connection.IsDisconnected)
        {
            if (_activeLesson is not null && !SameServer(_connectionSettings.ServerUrl, _settings.ServerUrl))
            {
                await ReconnectActiveLessonAsync();
            }
            else
            {
                await ConnectAsync(reenroll: false);
            }
        }
        else if (_connection.IsConnected)
        {
            await RefreshActiveLessonAsync();
            await RefreshProfileAsync();
        }
    }

    private async Task RefreshProfileAsync()
    {
        if (_settings.AgentId == Guid.Empty || string.IsNullOrWhiteSpace(_settings.AgentToken))
        {
            return;
        }

        try
        {
            var profile = await _enrollmentClient.GetProfileAsync(_settings, CancellationToken.None);
            if (_consecutiveProfileFailures > 0)
            {
                _logs.Information(
                    "Profile",
                    $"The agent profile refresh recovered after {_consecutiveProfileFailures} failed attempts.",
                    "profile_refresh_recovered");
                _consecutiveProfileFailures = 0;
            }
            _profileIsAssigned = profile.IsAssigned;
            var updated = _settings with
            {
                DisplayName = profile.DisplayName,
                Role = profile.Role,
                ClassroomId = profile.ClassroomId,
                IsShared = profile.IsShared
            };
            if (updated != _settings)
            {
                _settings = updated;
                await _settingsStore.SaveAsync(_settings);
                ApplySettingsToForm();
            }
            UpdateRolePanels();
        }
        catch (Exception exception)
        {
            _consecutiveProfileFailures++;
            // The current SignalR connection remains usable; retry on the next interval and
            // only surface a central warning when the HTTP profile endpoint stays unavailable.
            if (_consecutiveProfileFailures >= 3 &&
                DateTimeOffset.UtcNow - _lastProfileWarningUtc >= TimeSpan.FromMinutes(10))
            {
                _lastProfileWarningUtc = DateTimeOffset.UtcNow;
                _logs.Warning(
                    "Profile",
                    $"The agent profile could not be refreshed after {_consecutiveProfileFailures} attempts.",
                    exception,
                    "profile_refresh_failed");
            }
            else
            {
                _logs.Information(
                    "Profile",
                    $"The agent profile endpoint is temporarily unavailable (attempt {_consecutiveProfileFailures}).",
                    exception,
                    "profile_refresh_retry");
            }
        }
    }

    private async Task HandleCommandAsync(ClassroomCommand command)
    {
        _logs.Information("Command", $"Received command {command.Kind}.", "command_received");
        try
        {
            switch (command.Kind)
            {
                case ClassroomCommandKind.ShowMessage:
                    var message = command.Payload.GetProperty("message").GetString() ?? string.Empty;
                    await Dispatcher.InvokeAsync(() => MessageBox.Show(message, AgentStrings.TeacherMessageTitle, MessageBoxButton.OK, MessageBoxImage.Information));
                    break;
                case ClassroomCommandKind.LaunchApplication:
                    _applications.Launch(
                        command.Payload.GetProperty("applicationId").GetString() ?? string.Empty,
                        command.Payload.TryGetProperty("fileName", out var fileName) ? fileName.GetString() : null,
                        command.Payload.TryGetProperty("arguments", out var arguments) ? arguments.GetString() : null);
                    break;
                case ClassroomCommandKind.StartScreenShare:
                    var monitorIndex = command.Payload.TryGetProperty("monitorIndex", out var monitor) ? monitor.GetInt32() : 0;
                    var viewers = command.Payload.TryGetProperty("viewerAgentIds", out var viewerIds)
                        ? viewerIds.EnumerateArray().Select(value => value.GetGuid()).ToArray()
                        : [];
                    await StartSharingAsync(monitorIndex, viewers);
                    break;
                case ClassroomCommandKind.StopScreenShare:
                    await StopSharingAsync();
                    break;
                case ClassroomCommandKind.CheckForUpdate:
                    await CheckForUpdatesAsync();
                    break;
                case ClassroomCommandKind.StartBlackout:
                    await Dispatcher.InvokeAsync(StartBlackout);
                    break;
                case ClassroomCommandKind.StopBlackout:
                    await Dispatcher.InvokeAsync(StopBlackout);
                    break;
                case ClassroomCommandKind.StartStudentView:
                    var studentMonitor = command.Payload.TryGetProperty("monitorIndex", out var studentDisplay)
                        ? studentDisplay.GetInt32() : 0;
                    var studentViewers = command.Payload.TryGetProperty("viewerAgentIds", out var studentViewerIds) &&
                                         studentViewerIds.ValueKind == JsonValueKind.Array
                        ? studentViewerIds.EnumerateArray().Select(value => value.GetGuid()).ToArray()
                        : [];
                    await StartStudentViewAsync(studentMonitor, studentViewers);
                    break;
                case ClassroomCommandKind.StopStudentView:
                    await _studentCapture.StopAsync();
                    break;
                case ClassroomCommandKind.ShowMedia:
                    StartMediaTransfer(command.Payload);
                    break;
                case ClassroomCommandKind.StopMedia:
                    await Dispatcher.InvokeAsync(StopMedia);
                    break;
            }
            _logs.Information("Command", $"Completed command {command.Kind}.", "command_completed");
        }
        catch (Exception exception)
        {
            _logs.Error("Command", $"Command {command.Kind} failed.", exception, "command_failed");
            await Dispatcher.InvokeAsync(() => ActivityText.Text = $"{AgentStrings.FailurePrefix}: {exception.Message}");
        }
    }

    private void HandleScreenFrame(byte[] frame)
    {
        if (_settings.Role != AgentRole.Student || _closing)
        {
            return;
        }

        if (Interlocked.Exchange(ref _screenFramePending, 1) == 1)
        {
            return;
        }
        _ = Dispatcher.BeginInvoke(() =>
        {
            try
            {
                StopBlackout();
                StopMedia();
                _screenWindow ??= new ScreenDisplayWindow();
                _screenWindow.SetFrame(frame);
                if (!_screenWindow.IsVisible)
                {
                    _screenWindow.Show();
                }
                _screenDisplayTimeout.Stop();
                _screenDisplayTimeout.Start();
            }
            finally
            {
                Interlocked.Exchange(ref _screenFramePending, 0);
            }
        });
    }

    private void HandleScreenStopped() => Dispatcher.Invoke(CloseScreenDisplay);

    private void CloseScreenDisplay()
    {
        _screenDisplayTimeout.Stop();
        _screenWindow?.CloseFromAgent();
        _screenWindow = null;
    }

    private async void ShareButton_Click(object sender, RoutedEventArgs e) => await StartSharingAsync(0, []);

    private async Task StartSharingAsync(int monitorIndex, IReadOnlyCollection<Guid> viewers)
    {
        if (!_connection.IsConnected)
        {
            return;
        }

        await _screenCapture.StopAsync();
        _shareViewers = viewers.Distinct().ToArray();
        _screenCapture.Start(monitorIndex, (frame, cancellationToken) =>
            _connection.PublishFrameAsync(frame, _shareViewers, cancellationToken));
        await Dispatcher.InvokeAsync(() =>
        {
            ShareButton.IsEnabled = false;
            StopShareButton.IsEnabled = true;
            ActivityText.Text = AgentStrings.ScreenSharing;
        });
    }

    private async void StopShareButton_Click(object sender, RoutedEventArgs e) => await StopSharingAsync();

    private async Task StopSharingAsync()
    {
        await _screenCapture.StopAsync();
        if (_connection.IsConnected)
        {
            try
            {
                await _connection.PublishStoppedAsync(_shareViewers, CancellationToken.None);
            }
            catch (Exception exception)
            {
                _logs.Warning("ScreenShare", "The local capture stopped, but the server no longer accepted the stop notification.", exception, "screen_stop_notification_failed");
            }
        }
        _shareViewers = [];

        await Dispatcher.InvokeAsync(() =>
        {
            ShareButton.IsEnabled = _settings.Role == AgentRole.Teacher && _connection.IsConnected;
            StopShareButton.IsEnabled = false;
            ActivityText.Text = string.Empty;
        });
    }

    private async Task StartStudentViewAsync(int monitorIndex, IReadOnlyCollection<Guid> viewers)
    {
        await _studentCapture.StopAsync();
        var recipients = viewers.Distinct().ToArray();
        _studentCapture.Start(monitorIndex, (frame, cancellationToken) =>
            _connection.PublishStudentFrameAsync(frame, recipients, cancellationToken));
    }

    private void StartBlackout()
    {
        StopMedia();
        CloseScreenDisplay();
        StopBlackout();
        foreach (var screen in System.Windows.Forms.Screen.AllScreens)
        {
            var window = new BlackoutWindow(screen.Bounds);
            _blackoutWindows.Add(window);
            window.Show();
        }
    }

    private void StopBlackout()
    {
        foreach (var window in _blackoutWindows.ToArray())
        {
            window.CloseFromAgent();
        }
        _blackoutWindows.Clear();
    }

    private void StartMediaTransfer(JsonElement payload)
    {
        var cancellation = new CancellationTokenSource();
        CancellationTokenSource? previous;
        lock (_mediaTransferGate)
        {
            previous = _mediaTransferCts;
            _mediaTransferCts = cancellation;
        }
        previous?.Cancel();
        _ = RunMediaTransferAsync(payload.Clone(), cancellation);
    }

    private async Task RunMediaTransferAsync(JsonElement payload, CancellationTokenSource cancellation)
    {
        var mediaId = Guid.Empty;
        var lessonId = Guid.Empty;
        var expectedLength = 0L;
        string? path = null;
        long received = 0;
        try
        {
            mediaId = payload.GetProperty("mediaId").GetGuid();
            lessonId = payload.GetProperty("lessonId").GetGuid();
            var downloadUrl = payload.GetProperty("downloadUrl").GetString()
                              ?? throw new InvalidOperationException("Missing media URL.");
            var expectedHash = payload.GetProperty("sha256").GetString() ?? string.Empty;
            var fileName = Path.GetFileName(payload.GetProperty("fileName").GetString() ?? "media.bin");
            var contentType = payload.GetProperty("contentType").GetString() ?? "application/octet-stream";
            expectedLength = payload.TryGetProperty("fileSize", out var fileSize) ? fileSize.GetInt64() : 0;
            var directory = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "iWebClassroom",
                "media");
            Directory.CreateDirectory(directory);
            path = Path.Combine(directory, $"{Guid.NewGuid():N}-{fileName}");

            await TryReportMediaStatusAsync(lessonId, mediaId, "downloading", 0, expectedLength, null, cancellation.Token);
            var deliverySettings = _connectionSettings;
            (received, var total) = await DownloadMediaAsync(
                deliverySettings,
                downloadUrl,
                path,
                expectedLength,
                lessonId,
                mediaId,
                cancellation.Token);
            await using (var stream = File.OpenRead(path))
            {
                var actualHash = Convert.ToHexString(await SHA256.HashDataAsync(stream, cancellation.Token));
                if (!string.Equals(actualHash, expectedHash, StringComparison.OrdinalIgnoreCase))
                {
                    throw new InvalidOperationException(AgentStrings.UpdateHashInvalid);
                }
            }

            cancellation.Token.ThrowIfCancellationRequested();
            var isVisual = contentType.StartsWith("image/", StringComparison.OrdinalIgnoreCase) ||
                           contentType.StartsWith("video/", StringComparison.OrdinalIgnoreCase);
            if (isVisual)
            {
                MediaDisplayWindow? displayWindow = null;
                await Dispatcher.InvokeAsync(() =>
                {
                    StopBlackout();
                    CloseScreenDisplay();
                    CloseMediaDisplay();
                    _mediaPath = path;
                    displayWindow = new MediaDisplayWindow(path, contentType);
                    _mediaWindow = displayWindow;
                    displayWindow.Show();
                });
                await displayWindow!.Ready.WaitAsync(TimeSpan.FromSeconds(15), cancellation.Token);
            }
            else
            {
                // Office, PDF and text files are delivered to the agent and opened with the
                // Windows-associated application instead of being mistaken for a video.
                await Dispatcher.InvokeAsync(() =>
                    System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                    {
                        FileName = path,
                        UseShellExecute = true
                    }));
            }
            await TryReportMediaStatusAsync(
                lessonId, mediaId, "displayed", received, Math.Max(received, total), null, CancellationToken.None);
        }
        catch (OperationCanceledException)
        {
            await Dispatcher.InvokeAsync(CloseMediaDisplay);
            DeleteDownloadedMedia(path);
            if (lessonId != Guid.Empty && mediaId != Guid.Empty)
            {
                await TryReportMediaStatusAsync(
                    lessonId, mediaId, "cancelled", received, expectedLength, null, CancellationToken.None);
            }
        }
        catch (Exception exception)
        {
            await Dispatcher.InvokeAsync(CloseMediaDisplay);
            DeleteDownloadedMedia(path);
            _logs.Warning("Media", "The media file could not be downloaded or displayed.", exception, "media_delivery_failed");
            if (lessonId != Guid.Empty && mediaId != Guid.Empty)
            {
                await TryReportMediaStatusAsync(
                    lessonId, mediaId, "failed", received, expectedLength, exception.Message, CancellationToken.None);
            }
        }
        finally
        {
            lock (_mediaTransferGate)
            {
                if (ReferenceEquals(_mediaTransferCts, cancellation))
                {
                    _mediaTransferCts = null;
                }
            }
            cancellation.Dispose();
        }
    }

    private async Task<(long Received, long Total)> DownloadMediaAsync(
        AgentSettings deliverySettings,
        string downloadUrl,
        string path,
        long expectedLength,
        Guid lessonId,
        Guid mediaId,
        CancellationToken cancellationToken)
    {
        const int maximumAttempts = 3;
        long received = File.Exists(path) ? new FileInfo(path).Length : 0;
        var total = expectedLength;
        Exception? lastFailure = null;

        for (var attempt = 1; attempt <= maximumAttempts; attempt++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                using var handler = new SocketsHttpHandler
                {
                    PooledConnectionLifetime = TimeSpan.FromMinutes(2),
                    ConnectTimeout = TimeSpan.FromSeconds(10)
                };
                using var client = new HttpClient(handler)
                {
                    BaseAddress = new Uri(deliverySettings.ServerUrl),
                    Timeout = Timeout.InfiniteTimeSpan,
                    DefaultRequestVersion = System.Net.HttpVersion.Version11,
                    DefaultVersionPolicy = HttpVersionPolicy.RequestVersionExact
                };
                using var request = new HttpRequestMessage(HttpMethod.Get, downloadUrl);
                request.Headers.Add(HubProtocol.AgentIdHeader, deliverySettings.AgentId.ToString());
                request.Headers.Add(HubProtocol.AgentTokenHeader, deliverySettings.AgentToken);
                request.Headers.CacheControl = new System.Net.Http.Headers.CacheControlHeaderValue { NoCache = true };
                if (received > 0)
                {
                    request.Headers.Range = new System.Net.Http.Headers.RangeHeaderValue(received, null);
                }

                using var responseHeadersTimeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                responseHeadersTimeout.CancelAfter(TimeSpan.FromSeconds(received == 0 ? 20 : 30));
                using var response = await client.SendAsync(
                    request,
                    HttpCompletionOption.ResponseHeadersRead,
                    responseHeadersTimeout.Token);
                responseHeadersTimeout.CancelAfter(Timeout.InfiniteTimeSpan);
                response.EnsureSuccessStatusCode();

                var append = received > 0 && response.StatusCode == System.Net.HttpStatusCode.PartialContent;
                if (!append)
                {
                    received = 0;
                }
                total = response.Content.Headers.ContentRange?.Length ??
                        (response.Content.Headers.ContentLength is { } contentLength
                            ? received + contentLength
                            : expectedLength);

                await using var input = await response.Content.ReadAsStreamAsync(cancellationToken);
                await using var output = new FileStream(
                    path,
                    append ? FileMode.Append : FileMode.Create,
                    FileAccess.Write,
                    FileShare.None,
                    81920,
                    true);
                var buffer = new byte[81920];
                var lastReportedPercent = total > 0 ? (int)(received * 100 / total) - 10 : -10;
                while (true)
                {
                    using var readTimeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                    readTimeout.CancelAfter(TimeSpan.FromSeconds(30));
                    var count = await input.ReadAsync(buffer, readTimeout.Token);
                    if (count == 0)
                    {
                        break;
                    }

                    await output.WriteAsync(buffer.AsMemory(0, count), cancellationToken);
                    received += count;
                    var percent = total > 0 ? (int)(received * 100 / total) : 0;
                    if (percent >= lastReportedPercent + 5)
                    {
                        lastReportedPercent = percent;
                        await TryReportMediaStatusAsync(
                            lessonId, mediaId, "downloading", received, total, null, cancellationToken);
                    }
                }

                await output.FlushAsync(cancellationToken);
                if (received <= 0 || total > 0 && received < total)
                {
                    throw new IOException($"The media download ended at {received} of {total} bytes.");
                }

                return (received, total > 0 ? total : received);
            }
            catch (OperationCanceledException exception) when (!cancellationToken.IsCancellationRequested)
            {
                lastFailure = new TimeoutException("The media server did not send data within the expected time.", exception);
            }
            catch (Exception exception) when (exception is HttpRequestException or IOException)
            {
                lastFailure = exception;
            }

            if (attempt < maximumAttempts)
            {
                _logs.Information(
                    "Media",
                    $"Media download attempt {attempt} did not complete; retrying from byte {received}.",
                    lastFailure,
                    "media_download_retry");
                await TryReportMediaStatusAsync(
                    lessonId, mediaId, "downloading", received, total, lastFailure?.Message, CancellationToken.None);
                await Task.Delay(TimeSpan.FromSeconds(attempt * 2), cancellationToken);
            }
        }

        throw new HttpRequestException(
            $"The media file could not be downloaded after {maximumAttempts} attempts.",
            lastFailure);
    }

    private async Task TryReportMediaStatusAsync(
        Guid lessonId,
        Guid mediaId,
        string status,
        long bytesReceived,
        long totalBytes,
        string? error,
        CancellationToken cancellationToken)
    {
        try
        {
            var deliverySettings = _connectionSettings;
            using var client = new HttpClient { BaseAddress = new Uri(deliverySettings.ServerUrl), Timeout = TimeSpan.FromSeconds(5) };
            client.DefaultRequestHeaders.Add(HubProtocol.AgentIdHeader, deliverySettings.AgentId.ToString());
            client.DefaultRequestHeaders.Add(HubProtocol.AgentTokenHeader, deliverySettings.AgentToken);
            using var response = await client.PostAsJsonAsync(
                $"/api/v1/agent/media/{lessonId:D}/{mediaId:D}/status",
                new MediaDeliveryReport(status, bytesReceived, totalBytes, error),
                cancellationToken);
            response.EnsureSuccessStatusCode();
        }
        catch (Exception exception)
        {
            _logs.Information(
                "Media",
                $"Media delivery status '{status}' could not be reported immediately.",
                exception,
                "media_status_retry");
        }
    }

    private static void DeleteDownloadedMedia(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return;
        }

        try { File.Delete(path); } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }

    private void StopMedia()
    {
        lock (_mediaTransferGate)
        {
            _mediaTransferCts?.Cancel();
        }
        CloseMediaDisplay();
    }

    private void CloseMediaDisplay()
    {
        _mediaWindow?.CloseFromAgent();
        _mediaWindow = null;
        if (!string.IsNullOrWhiteSpace(_mediaPath))
        {
            try { File.Delete(_mediaPath); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            _mediaPath = null;
        }
    }

    private async Task CheckForUpdatesAsync()
    {
        try
        {
            if (await _updates.CheckAndStartAsync(_settings, CancellationToken.None))
            {
                await Dispatcher.InvokeAsync(() =>
                {
                    ActivityText.Text = AgentStrings.InstallingUpdate;
                });
                await DisposeAgentAsync();
                await Dispatcher.InvokeAsync(() => ((App)System.Windows.Application.Current).ShutdownAgent());
            }
        }
        catch (Exception exception)
        {
            _logs.Error("Update", "The update check failed.", exception, "update_check_failed");
            await Dispatcher.InvokeAsync(() => ActivityText.Text = $"{AgentStrings.UpdatePrefix}: {exception.Message}");
        }
    }

    private AgentRole SelectedRole() => ((ComboBoxItem)RoleCombo.SelectedItem).Tag?.ToString() == "Teacher"
        ? AgentRole.Teacher
        : AgentRole.Student;

    private void SharedComputerCheck_Changed(object sender, RoutedEventArgs e) => UpdateAssignmentMode();

    private void UpdateAssignmentMode()
    {
        if (ClassroomText is null || RoleCombo is null || SharedRoomsPanel is null)
        {
            return;
        }

        var shared = SharedComputerCheck.IsChecked == true;
        ClassroomText.IsEnabled = !shared;
        RoleCombo.IsEnabled = !shared;
        if (shared)
        {
            ClassroomText.Text = "PARTILHADO";
            RoleCombo.SelectedIndex = 0;
        }

        UpdateSharedLessonPanels();
    }

    private void UpdateSharedLessonPanels()
    {
        if (SharedRoomsPanel is null || ActiveLessonPanel is null)
        {
            return;
        }

        var student = _settings.Role == AgentRole.Student;
        var sharedStudent = _settings.IsShared && student;
        SharedRoomsPanel.Visibility = sharedStudent && _activeLesson is null && _connection.IsConnected
            ? Visibility.Visible
            : Visibility.Collapsed;
        ActiveLessonPanel.Visibility = student && _activeLesson is not null
            ? Visibility.Visible
            : Visibility.Collapsed;
        UpdateActiveLessonConnectionState();
    }

    private void SetActiveLesson(LessonSessionSummary lesson, string? studentName = null)
    {
        var wasEmpty = _activeLesson is null || _activeLesson.LessonId != lesson.LessonId;
        _activeLesson = lesson;
        var participantName = lesson.Participants
            .FirstOrDefault(item => item.AgentId == _connectionSettings.AgentId)?.StudentName;
        _activeStudentName = string.IsNullOrWhiteSpace(studentName)
            ? participantName ?? (_settings.IsShared ? _activeStudentName : _settings.DisplayName)
            : studentName.Trim();
        ActiveLessonRoomText.Text = string.IsNullOrWhiteSpace(lesson.JoinCode)
            ? lesson.RoomName
            : $"{lesson.RoomName} · {AgentStrings.RoomCode}: {lesson.JoinCode}";
        ActiveLessonTeacherText.Text = lesson.TeacherDisplayName;
        ActiveLessonEmailText.Text = string.IsNullOrWhiteSpace(lesson.TeacherEmail)
            ? AgentStrings.NotAvailable
            : lesson.TeacherEmail;
        ActiveLessonStudentText.Text = string.IsNullOrWhiteSpace(_activeStudentName)
            ? AgentStrings.NotAvailable
            : _activeStudentName;
        ActiveLessonEndsText.Text = lesson.ExpiresAtUtc.ToLocalTime().ToString("g", System.Globalization.CultureInfo.CurrentCulture);
        UpdateSharedLessonPanels();
        StartThumbnailCapture();
        if (_settings.Role == AgentRole.Student && _connection.IsConnected)
        {
            _ = RefreshLessonDocumentsAsync(notifyNew: true);
        }
        if (wasEmpty && _settings.Role == AgentRole.Student)
        {
            _ = Dispatcher.BeginInvoke(() => MessageBox.Show(
                AgentStrings.Format(nameof(AgentStrings.LessonStartedMessage), lesson.RoomName, lesson.TeacherDisplayName),
                AgentStrings.LessonStartedTitle,
                MessageBoxButton.OK,
                MessageBoxImage.Information));
        }
    }

    private void StartThumbnailCapture()
    {
        if (_settings.Role != AgentRole.Student || !_connection.IsConnected || _activeLesson is null)
        {
            return;
        }

        _thumbnailCapture.Start(0,
            (frame, cancellationToken) => _connection.PublishStudentThumbnailAsync(frame, cancellationToken),
            maxWidth: 480, maxHeight: 270, quality: 48, intervalMilliseconds: 2000);
    }

    private void ClearActiveLesson()
    {
        _ = _thumbnailCapture.StopAsync();
        _activeLesson = null;
        _activeStudentName = string.Empty;
        RoomCodeText.Clear();
        StudentNameText.Clear();
        StopBlackout();
        StopMedia();
        CloseScreenDisplay();
        _lessonDocuments = [];
        _knownTeacherDocumentIds.Clear();
        RenderLessonDocuments();
        UpdateSharedLessonPanels();
    }

    private async Task RefreshLessonDocumentsAsync(bool notifyNew = false)
    {
        if (_activeLesson is null || _settings.Role != AgentRole.Student || !_connection.IsConnected)
        {
            _lessonDocuments = [];
            RenderLessonDocuments();
            return;
        }

        try
        {
            var documents = await _roomJoinClient.GetDocumentsAsync(
                _connectionSettings,
                _activeLesson.LessonId,
                CancellationToken.None);
            var newCount = documents.Count(document => !_knownTeacherDocumentIds.Contains(document.DocumentId));
            _lessonDocuments = documents;
            _knownTeacherDocumentIds.Clear();
            foreach (var document in documents)
            {
                _knownTeacherDocumentIds.Add(document.DocumentId);
            }
            RenderLessonDocuments();
            if (notifyNew && newCount > 0)
            {
                ((App)System.Windows.Application.Current).NotifyDocumentsAvailable();
            }
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException or JsonException)
        {
            _logs.Information(
                "Documents",
                "The lesson document list could not be refreshed immediately.",
                exception,
                "lesson_documents_retry");
        }
    }

    private void RenderLessonDocuments()
    {
        if (LessonDocumentsPanel is null)
        {
            return;
        }

        LessonDocumentsPanel.Children.Clear();
        if (_lessonDocuments.Count == 0)
        {
            LessonDocumentsPanel.Children.Add(new TextBlock
            {
                Text = AgentStrings.NoLessonDocuments,
                Foreground = (System.Windows.Media.Brush)FindResource("MutedBrush"),
                TextWrapping = TextWrapping.Wrap
            });
            return;
        }

        foreach (var document in _lessonDocuments)
        {
            var row = new Grid { Margin = new Thickness(0, 0, 0, 8) };
            row.ColumnDefinitions.Add(new ColumnDefinition());
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var description = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            description.Children.Add(new TextBlock
            {
                Text = document.FileName,
                FontWeight = FontWeights.SemiBold,
                TextTrimming = TextTrimming.CharacterEllipsis
            });
            description.Children.Add(new TextBlock
            {
                Text = FormatFileSize(document.FileSize),
                Foreground = (System.Windows.Media.Brush)FindResource("MutedBrush"),
                FontSize = 11
            });
            var button = new System.Windows.Controls.Button
            {
                Content = AgentStrings.DownloadDocument,
                Tag = document,
                MinWidth = 110,
                Margin = new Thickness(14, 0, 0, 0),
                Style = (Style)FindResource("SecondaryButtonStyle")
            };
            button.Click += async (_, _) => await DownloadLessonDocumentAsync(document, button);
            Grid.SetColumn(button, 1);
            row.Children.Add(description);
            row.Children.Add(button);
            LessonDocumentsPanel.Children.Add(row);
        }
    }

    private async Task DownloadLessonDocumentAsync(LessonDocumentSummary document, System.Windows.Controls.Button button)
    {
        if (_activeLesson is null)
        {
            return;
        }

        var extension = Path.GetExtension(document.FileName);
        var dialog = new Microsoft.Win32.SaveFileDialog
        {
            FileName = document.FileName,
            AddExtension = true,
            DefaultExt = extension,
            Filter = $"{AgentStrings.LessonDocuments}|*{extension}|All files|*.*",
            OverwritePrompt = true,
            InitialDirectory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads")
        };
        if (dialog.ShowDialog(this) != true)
        {
            return;
        }

        button.IsEnabled = false;
        try
        {
            var progress = new Progress<int>(value =>
                ActivityText.Text = AgentStrings.Format(nameof(AgentStrings.DownloadingDocument), document.FileName, value));
            await _roomJoinClient.DownloadDocumentAsync(
                _connectionSettings,
                _activeLesson.LessonId,
                document.DocumentId,
                dialog.FileName,
                progress,
                CancellationToken.None);
            ActivityText.Text = AgentStrings.Format(nameof(AgentStrings.DocumentSaved), dialog.FileName);
        }
        catch (Exception exception) when (exception is HttpRequestException or IOException or TaskCanceledException)
        {
            try { File.Delete(dialog.FileName); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            _logs.Warning("Documents", "A lesson document could not be downloaded.", exception, "lesson_document_download_failed");
            MessageBox.Show(this, AgentStrings.DocumentDownloadFailed, AgentStrings.AppTitle, MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        finally
        {
            button.IsEnabled = true;
        }
    }

    private async void StudentDocumentUploadButton_Click(object sender, RoutedEventArgs e)
    {
        if (_activeLesson is null)
        {
            return;
        }

        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            CheckFileExists = true,
            Multiselect = false,
            Filter = $"{AgentStrings.LessonDocuments}|*.pdf;*.doc;*.docx;*.xls;*.xlsx;*.ppt;*.pptx|All files|*.*"
        };
        if (dialog.ShowDialog(this) != true)
        {
            return;
        }
        var file = new FileInfo(dialog.FileName);
        if (file.Length is < 1 or > 100_000_000)
        {
            MessageBox.Show(this, AgentStrings.DocumentUploadFailed, AgentStrings.AppTitle, MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        StudentDocumentUploadButton.IsEnabled = false;
        ActivityText.Text = AgentStrings.SendDocumentToTeacher;
        try
        {
            await _roomJoinClient.UploadDocumentAsync(
                _connectionSettings,
                _activeLesson.LessonId,
                dialog.FileName,
                CancellationToken.None);
            ActivityText.Text = AgentStrings.DocumentUploaded;
            MessageBox.Show(this, AgentStrings.DocumentUploaded, AgentStrings.AppTitle, MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception exception) when (exception is HttpRequestException or IOException or TaskCanceledException)
        {
            _logs.Warning("Documents", "A student document could not be uploaded.", exception, "lesson_document_upload_failed");
            MessageBox.Show(this, AgentStrings.DocumentUploadFailed, AgentStrings.AppTitle, MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        finally
        {
            StudentDocumentUploadButton.IsEnabled = true;
        }
    }

    private static string FormatFileSize(long bytes) => bytes >= 1_000_000
        ? $"{bytes / 1_000_000d:0.0} MB"
        : $"{Math.Max(1, bytes / 1_000d):0} KB";

    private void UpdateActiveLessonConnectionState()
    {
        if (ActiveLessonConnectionText is null)
        {
            return;
        }

        ActiveLessonConnectionText.Text = _connection.IsConnected
            ? AgentStrings.ConnectedToLesson
            : AgentStrings.ReconnectingToLesson;
    }

    private async Task RefreshActiveLessonAsync()
    {
        if (_settings.Role != AgentRole.Student ||
            _connectionSettings.AgentId == Guid.Empty || string.IsNullOrWhiteSpace(_connectionSettings.AgentToken))
        {
            return;
        }

        try
        {
            var lesson = await _roomJoinClient.GetActiveLessonAsync(_connectionSettings, CancellationToken.None);
            if (lesson is not null)
            {
                SetActiveLesson(lesson);
            }
            else if (_activeLesson is not null)
            {
                await LeaveActiveLessonAsync(_activeLesson.LessonId);
            }
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException or JsonException)
        {
            // Keep the active lesson visible during a transient outage. The SignalR connection
            // and the next 30-second refresh independently confirm when the lesson has ended.
            UpdateActiveLessonConnectionState();
            _logs.Information("Room", "The active lesson could not be refreshed immediately.", exception, "lesson_status_retry");
        }
    }

    private async Task LeaveActiveLessonAsync(Guid lessonId)
    {
        if (_activeLesson is null || _activeLesson.LessonId != lessonId)
        {
            return;
        }

        var wasRoaming = !SameServer(_connectionSettings.ServerUrl, _settings.ServerUrl);
        ClearActiveLesson();
        ActivityText.Text = string.Empty;
        if (wasRoaming)
        {
            _connectionSettings = _settings;
            await Task.Delay(150);
            await ConnectAsync(reenroll: false);
        }
    }

    private async Task ReconnectActiveLessonAsync()
    {
        if (!await _connectionAttempt.WaitAsync(0))
        {
            return;
        }

        SetBusy(true, AgentStrings.ReconnectingToLesson);
        try
        {
            await _connection.ConnectAsync(_connectionSettings, CancellationToken.None);
            var lesson = await _roomJoinClient.GetActiveLessonAsync(_connectionSettings, CancellationToken.None);
            if (lesson is null)
            {
                ClearActiveLesson();
                _connectionSettings = _settings;
                await _connection.ConnectAsync(_connectionSettings, CancellationToken.None);
                await RefreshProfileAsync();
            }
            else
            {
                _consecutiveLessonReconnectFailures = 0;
                SetActiveLesson(lesson);
                StatusText.Text = AgentStrings.Connected;
            }
        }
        catch (Exception exception)
        {
            _consecutiveLessonReconnectFailures++;
            StatusText.Text = AgentStrings.ConnectionError;
            UpdateActiveLessonConnectionState();
            if (_consecutiveLessonReconnectFailures >= 3)
            {
                _logs.Warning(
                    "Room",
                    "The roaming lesson server remained unreachable; the computer returned to its usual server.",
                    exception,
                    "lesson_roaming_unreachable");
                _consecutiveLessonReconnectFailures = 0;
                ClearActiveLesson();
                _connectionSettings = _settings;
                try
                {
                    await _connection.ConnectAsync(_connectionSettings, CancellationToken.None);
                    await RefreshProfileAsync();
                    StatusText.Text = AgentStrings.Connected;
                }
                catch (Exception homeException)
                {
                    _logs.Information(
                        "Connection",
                        "The usual local server is also temporarily unavailable.",
                        homeException,
                        "home_server_retry");
                }
            }
            else
            {
                _logs.Information("Room", "The active lesson connection will be retried automatically.", exception, "lesson_reconnect_retry");
            }
        }
        finally
        {
            SetBusy(false, string.Empty);
            _connectionAttempt.Release();
        }
    }

    private static bool SameServer(string left, string right) =>
        string.Equals(left.TrimEnd('/'), right.TrimEnd('/'), StringComparison.OrdinalIgnoreCase);

    private async void JoinRoomButton_Click(object sender, RoutedEventArgs e)
    {
        var roomCode = RoomCodeText.Text.Trim();
        if (roomCode.Length != 6 || roomCode.Any(character => !char.IsAsciiDigit(character)))
        {
            MessageBox.Show(this, AgentStrings.InvalidRoomCode, AgentStrings.AppTitle, MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        SetBusy(true, AgentStrings.Connecting);
        try
        {
            var studentName = Required(StudentNameText.Text, AgentStrings.StudentName);
            var resolution = await _roomJoinClient.ResolveAsync(_settings, roomCode, studentName, CancellationToken.None);
            LessonSessionSummary joined;
            if (resolution.IsLocal && resolution.Lesson is not null)
            {
                _connectionSettings = _settings;
                await _connection.ConnectAsync(_connectionSettings, CancellationToken.None);
                joined = resolution.Lesson;
            }
            else
            {
                joined = await JoinRemoteRoomAsync(resolution);
            }

            RoomCodeText.Clear();
            SetActiveLesson(joined, studentName);
            ActivityText.Text = AgentStrings.Format(nameof(AgentStrings.RoomJoined), joined.RoomName);
            _logs.Information("Room", $"Joined room {joined.RoomName} ({roomCode}).", "room_joined");
        }
        catch (Exception exception)
        {
            _logs.Error("Room", $"Could not join room {roomCode}.", exception, "room_join_failed");
            MessageBox.Show(this, exception.Message, AgentStrings.AppTitle, MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        finally
        {
            SetBusy(false, ActivityText.Text);
        }
    }

    private async Task<LessonSessionSummary> JoinRemoteRoomAsync(ResolveRoomResponse resolution)
    {
        if (string.IsNullOrWhiteSpace(resolution.HandoffToken) || resolution.ServerUrls.Count == 0)
        {
            throw new InvalidOperationException(AgentStrings.RoomLookupUnavailable);
        }

        Exception? lastError = null;
        foreach (var serverUrl in resolution.ServerUrls)
        {
            if (!Uri.TryCreate(serverUrl, UriKind.Absolute, out var destination))
            {
                continue;
            }

            try
            {
                var secureDestination = await _trustBootstrapper.EnsureTrustedAsync(
                    destination, CancellationToken.None);
                var roaming = await _roomJoinClient.RoamAsync(
                    secureDestination, resolution.HandoffToken, CancellationToken.None);
                var roamingSettings = _settings with
                {
                    ServerUrl = secureDestination.ToString().TrimEnd('/'),
                    AgentId = roaming.Enrollment.AgentId,
                    AgentToken = roaming.Enrollment.AgentToken,
                    Role = AgentRole.Student,
                    ClassroomId = "PARTILHADO",
                    IsShared = true
                };
                await _connection.ConnectAsync(roamingSettings, CancellationToken.None);
                _connectionSettings = roamingSettings;
                return roaming.Lesson;
            }
            catch (Exception exception)
            {
                lastError = exception;
            }
        }

        throw new InvalidOperationException(lastError?.Message ?? AgentStrings.RoomLookupUnavailable);
    }

    private static string Required(string value, string field)
    {
        var result = value.Trim();
        return string.IsNullOrWhiteSpace(result) ? throw new InvalidOperationException(AgentStrings.Format(nameof(AgentStrings.RequiredField), field)) : result;
    }

    private void SetBusy(bool busy, string activity)
    {
        _busy = busy;
        UpdateConnectionControls();
        ActivityText.Text = activity;
    }

    private async Task RecordUsageMinuteAsync()
    {
        try
        {
            await _usage.RecordConnectedMinuteAsync(_connection.IsConnected);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            _logs.Warning("Usage", "Agent usage statistics could not be persisted.", exception, "usage_persist_failed");
        }
    }

    private async Task UploadBackgroundDataAsync()
    {
        await _logs.UploadAsync(_settings, CancellationToken.None);
        try
        {
            await _usage.UploadAsync(_settings, CancellationToken.None);
        }
        catch (Exception exception) when (exception is HttpRequestException or IOException or TaskCanceledException)
        {
            _logs.Warning("Usage", "Agent usage statistics could not be sent to the local server.", exception, "usage_upload_failed");
        }
    }

    private void UpdateConnectionControls()
    {
        ConnectButton.Visibility = _connection.IsConnected ? Visibility.Collapsed : Visibility.Visible;
        ConnectButton.IsEnabled = !_busy;
    }

    private void UpdateRolePanels()
    {
        var teacher = _profileIsAssigned && _settings.Role == AgentRole.Teacher &&
                      (_settings.IsShared || HasFixedRoom());
        UpdateAgentChrome(teacher);
        TeacherConsolePanel.Visibility = teacher ? Visibility.Visible : Visibility.Collapsed;
        UpdateSharedLessonPanels();
        if (teacher && _connection.IsConnected && IsVisible)
        {
            _ = EnsureTeacherConsoleAsync();
        }
        else if (!teacher && _teacherConsoleServer is not null)
        {
            _teacherConsoleServer = null;
            TeacherConsole.CoreWebView2?.Reload();
        }
    }

    private bool HasFixedRoom() => !string.IsNullOrWhiteSpace(_settings.ClassroomId) &&
        !string.Equals(_settings.ClassroomId, "PENDENTE", StringComparison.OrdinalIgnoreCase);

    private bool CanOpenFixedConsole(string source) =>
        _profileIsAssigned && _settings.Role == AgentRole.Teacher && !_settings.IsShared &&
        HasFixedRoom() && _connection.IsConnected &&
        Uri.TryCreate(_settings.ServerUrl, UriKind.Absolute, out var server) &&
        server.Scheme == Uri.UriSchemeHttps &&
        new Uri(server, "/?embedded=agent&fixed=1").AbsoluteUri == source &&
        TeacherConsole.CoreWebView2?.Source == source;

    private async void OnTeacherConsoleMessage(object? sender, CoreWebView2WebMessageReceivedEventArgs args)
    {
        var source = args.Source;
        if (args.WebMessageAsJson != "\"fixed-session\"" || !CanOpenFixedConsole(source)) return;
        var agentId = _settings.AgentId;
        try
        {
            using var client = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false })
            {
                BaseAddress = new Uri(source), Timeout = TimeSpan.FromSeconds(15)
            };
            client.DefaultRequestHeaders.Add(HubProtocol.AgentIdHeader, agentId.ToString());
            client.DefaultRequestHeaders.Add(HubProtocol.AgentTokenHeader, _settings.AgentToken);
            using var response = await client.PostAsync("/api/v1/teacher/embedded-session", null);
            response.EnsureSuccessStatusCode();
            var session = await response.Content.ReadFromJsonAsync<TeacherSessionResponse>();
            if (session is not null && agentId == _settings.AgentId && CanOpenFixedConsole(source))
                TeacherConsole.CoreWebView2?.PostWebMessageAsString(session.SessionToken);
        }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException or JsonException or InvalidOperationException)
        {
            _logs.Warning("TeacherConsole", "Fixed classroom session unavailable.", eventCode: "fixed_session_failed");
        }
    }

    private void UpdateAgentChrome(bool teacherConsoleMode)
    {
        AgentSidebar.Visibility = Visibility.Visible;
        SidebarColumn.Width = teacherConsoleMode ? new GridLength(128) : new GridLength(250);
        AgentSidebarLayout.Margin = teacherConsoleMode ? new Thickness(14, 18, 14, 16) : new Thickness(24, 28, 24, 22);
        AgentBrand.HorizontalAlignment = teacherConsoleMode
            ? System.Windows.HorizontalAlignment.Center
            : System.Windows.HorizontalAlignment.Left;
        AgentBrandCopy.Visibility = teacherConsoleMode ? Visibility.Collapsed : Visibility.Visible;
        AgentNavigation.Visibility = teacherConsoleMode ? Visibility.Collapsed : Visibility.Visible;
        AgentInformation.Visibility = teacherConsoleMode ? Visibility.Collapsed : Visibility.Visible;
        AgentStatusCard.Padding = teacherConsoleMode ? new Thickness(10) : new Thickness(16);
        AgentHeader.Visibility = teacherConsoleMode ? Visibility.Collapsed : Visibility.Visible;
        AgentHeaderRow.Height = teacherConsoleMode ? new GridLength(0) : new GridLength(82);
        AgentFooter.Visibility = teacherConsoleMode ? Visibility.Collapsed : Visibility.Visible;
        AgentContentHost.Margin = teacherConsoleMode ? new Thickness(0) : new Thickness(32, 28, 32, 28);
        TeacherConsolePanel.CornerRadius = teacherConsoleMode ? new CornerRadius(0) : new CornerRadius(16);
        TeacherConsolePanel.BorderThickness = teacherConsoleMode ? new Thickness(0) : new Thickness(1);
    }

    private async Task EnsureTeacherConsoleAsync()
    {
        await _teacherConsoleInitialization.WaitAsync();
        try
        {
            if (_closing)
            {
                return;
            }

            if (!Uri.TryCreate(_settings.ServerUrl, UriKind.Absolute, out var serverUri))
            {
                throw new InvalidOperationException(AgentStrings.InvalidServer);
            }

            var userDataFolder = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "iWebClassroom", "WebView2", "TeacherConsole");
            _teacherConsoleEnvironment ??= await CoreWebView2Environment.CreateAsync(userDataFolder: userDataFolder);
            if (TeacherConsole.CoreWebView2 is null)
            {
                await TeacherConsole.EnsureCoreWebView2Async(_teacherConsoleEnvironment);
            }
            var webView = TeacherConsole.CoreWebView2
                          ?? throw new InvalidOperationException("Microsoft Edge WebView2 could not be initialized.");
            if (!_teacherConsoleHandlersAttached)
            {
                webView.WebMessageReceived += OnTeacherConsoleMessage;
                webView.Settings.AreDevToolsEnabled = false;
                webView.Settings.AreDefaultContextMenusEnabled = false;
                webView.NavigationStarting += (_, args) =>
                {
                    if (Uri.TryCreate(args.Uri, UriKind.Absolute, out var destination) &&
                        Uri.TryCreate(_settings.ServerUrl, UriKind.Absolute, out var allowed) &&
                        !string.Equals(destination.Authority, allowed.Authority, StringComparison.OrdinalIgnoreCase))
                    {
                        args.Cancel = true;
                    }
                };
                webView.NewWindowRequested += (_, args) =>
                {
                    args.Handled = true;
                    if (Uri.TryCreate(args.Uri, UriKind.Absolute, out var destination) &&
                        Uri.TryCreate(_settings.ServerUrl, UriKind.Absolute, out var allowed) &&
                        string.Equals(destination.Authority, allowed.Authority, StringComparison.OrdinalIgnoreCase))
                    {
                        webView.Navigate(destination.AbsoluteUri);
                    }
                };
                webView.NavigationCompleted += (_, args) =>
                {
                    if (args.IsSuccess)
                    {
                        TeacherConsoleErrorPanel.Visibility = Visibility.Collapsed;
                        TeacherConsole.Visibility = Visibility.Visible;
                        return;
                    }

                    _logs.Warning(
                        "TeacherConsole",
                        $"The embedded teacher console navigation failed: {args.WebErrorStatus}.",
                        eventCode: "teacher_console_navigation_failed");
                    TeacherConsole.Visibility = Visibility.Collapsed;
                    TeacherConsoleErrorPanel.Visibility = Visibility.Visible;
                };
                webView.ProcessFailed += (_, args) =>
                {
                    _logs.Warning(
                        "TeacherConsole",
                        $"The embedded teacher console process failed: {args.ProcessFailedKind}.",
                        eventCode: "teacher_console_process_failed");
                    _teacherConsoleServer = null;
                    TeacherConsole.Visibility = Visibility.Collapsed;
                    TeacherConsoleErrorPanel.Visibility = Visibility.Visible;
                };
                _teacherConsoleHandlersAttached = true;
            }

            var target = new Uri(serverUri, _settings.IsShared ? "/?embedded=agent" : "/?embedded=agent&fixed=1").AbsoluteUri;
            var key = $"{target}|{_settings.AgentId}|{_settings.ClassroomId}";
            if (_teacherConsoleServer != key)
            {
                webView.Navigate(target);
                _teacherConsoleServer = key;
            }
            TeacherConsoleErrorPanel.Visibility = Visibility.Collapsed;
            TeacherConsole.Visibility = Visibility.Visible;
        }
        catch (Exception exception)
        {
            _logs.Warning("TeacherConsole", "The embedded teacher console could not be initialized.", exception, "teacher_console_failed");
            TeacherConsole.Visibility = Visibility.Collapsed;
            TeacherConsoleErrorPanel.Visibility = Visibility.Visible;
        }
        finally
        {
            _teacherConsoleInitialization.Release();
        }
    }

    private async void RetryTeacherConsole_Click(object sender, RoutedEventArgs e)
    {
        _teacherConsoleServer = null;
        await EnsureTeacherConsoleAsync();
    }

    internal string TrayStatus => StatusText.Text;
    internal string TrayAssignment => AssignmentText.Text;
    internal string TrayServer => _settings.ServerUrl;
    internal string TrayComputer => string.IsNullOrWhiteSpace(_settings.DisplayName) ? Environment.MachineName : _settings.DisplayName;

    internal void ShowFromTray()
    {
        if (!IsVisible)
        {
            Show();
        }
        if (WindowState == WindowState.Minimized)
        {
            WindowState = WindowState.Normal;
        }
        Activate();
        Topmost = true;
        Topmost = false;
        Focus();
        UpdateRolePanels();
    }

    internal async Task RefreshFromTrayAsync()
    {
        await MaintainConnectionAsync();
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        if (!((App)System.Windows.Application.Current).IsShuttingDown)
        {
            e.Cancel = true;
            Hide();
            ((App)System.Windows.Application.Current).NotifyStillRunning();
            return;
        }

        base.OnClosing(e);
    }

    private async Task DisposeAgentAsync()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _closing = true;
        _profileTimer.Stop();
        _logUploadTimer.Stop();
        _usageTimer.Stop();
        await UploadBackgroundDataAsync();
        await _studentCapture.DisposeAsync();
        await _thumbnailCapture.DisposeAsync();
        await _screenCapture.DisposeAsync();
        await _connection.DisposeAsync();
        _screenWindow?.CloseFromAgent();
        StopBlackout();
        StopMedia();
        TeacherConsole.Dispose();
    }

    protected override async void OnClosed(EventArgs e)
    {
        await DisposeAgentAsync();
        base.OnClosed(e);
    }
}
