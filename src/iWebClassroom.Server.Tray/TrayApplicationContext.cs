using System.Diagnostics;
using System.Drawing.Drawing2D;
using System.Net.Http.Json;
using System.Reflection;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace IWebClassroom.Server.Tray;

internal sealed class TrayApplicationContext : ApplicationContext
{
    private readonly string _secureBaseUrl;
    private readonly bool _cloudMode;
    private readonly NotifyIcon _notifyIcon;
    private readonly ToolStripMenuItem _statusItem;
    private readonly ToolStripMenuItem _versionItem;
    private readonly System.Windows.Forms.Timer _timer;
    private readonly HttpClient _client;
    private readonly Icon _icon;
    private readonly IntPtr _iconHandle;
    private bool _disposed;

    public TrayApplicationContext(bool cloudMode = false)
    {
        _cloudMode = cloudMode;
        _secureBaseUrl = cloudMode ? ReadCloudBaseUrl() : "https://localhost:7443";
        (_icon, _iconHandle) = CreateLogoIcon();
        var menu = new ContextMenuStrip();
        menu.Items.Add(Item(cloudMode
            ? Text("Abrir estado do servidor Cloud", "Open Cloud Server status", "Abrir estado del servidor Cloud")
            : Text("Abrir administração local", "Open local administration", "Abrir administración local"), (_, _) => Open(cloudMode ? "/cloud-status.html" : "/admin.html"), true));
        menu.Items.Add(Item(Text("Abrir consola do professor", "Open teacher console", "Abrir consola del profesor"), (_, _) => Open("/")));
        menu.Items.Add(new ToolStripSeparator());
        _statusItem = Item(Text("Estado: a verificar…", "Status: checking…", "Estado: comprobando…"), null);
        _statusItem.Enabled = false;
        _versionItem = Item($"{Text("Versão", "Version", "Versión")}: {Assembly.GetExecutingAssembly().GetName().Version}", null);
        _versionItem.Enabled = false;
        menu.Items.Add(_statusItem);
        menu.Items.Add(_versionItem);
        menu.Items.Add(Item(Text("Copiar endereço seguro", "Copy secure address", "Copiar dirección segura"), (_, _) => CopyAddress()));
        menu.Items.Add(Item(Text("Abrir pasta de registos", "Open log folder", "Abrir carpeta de registros"), (_, _) => OpenLogs()));
        menu.Items.Add(Item(Text("Atualizar estado", "Refresh status", "Actualizar estado"), async (_, _) => await RefreshStatusAsync()));
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(Item(Text("Sair do ícone", "Exit tray icon", "Cerrar icono"), (_, _) => ExitThread()));

        _notifyIcon = new NotifyIcon
        {
            Icon = _icon,
            Text = cloudMode ? "iWebClassroom Cloud Server" : "iWebClassroom Server",
            ContextMenuStrip = menu,
            Visible = true
        };
        _notifyIcon.DoubleClick += (_, _) => Open(_cloudMode ? "/cloud-status.html" : "/admin.html");

        var handler = new HttpClientHandler
        {
            ServerCertificateCustomValidationCallback = (_, certificate, _, errors) =>
                errors == System.Net.Security.SslPolicyErrors.None ||
                certificate?.Subject.Contains(Environment.MachineName, StringComparison.OrdinalIgnoreCase) == true
        };
        _client = new HttpClient(handler) { BaseAddress = new Uri(_secureBaseUrl), Timeout = TimeSpan.FromSeconds(5) };
        _timer = new System.Windows.Forms.Timer { Interval = 30_000 };
        _timer.Tick += async (_, _) => await RefreshStatusAsync();
        _timer.Start();
        _ = RefreshStatusAsync();
    }

    private async Task RefreshStatusAsync()
    {
        try
        {
            var health = await _client.GetFromJsonAsync<HealthResponse>("/health");
            _statusItem.Text = Text("Estado: online", "Status: online", "Estado: online");
            _versionItem.Text = $"{Text("Versão", "Version", "Versión")}: {health?.Version ?? "—"}";
            var certificateState = _cloudMode && health?.PublicCertificate != true
                ? Text(" · certificado local", " · local certificate", " · certificado local")
                : string.Empty;
            _notifyIcon.Text = $"{(_cloudMode ? "iWebClassroom Cloud" : "iWebClassroom Server")} · {Text("online", "online", "online")}{certificateState}";
            if (_cloudMode && health?.CentralManagementReachable != true)
            {
                _statusItem.Text = Text("Estado: online · gestão central sem contacto", "Status: online · central management unavailable", "Estado: online · gestión central sin contacto");
            }
        }
        catch
        {
            _statusItem.Text = Text("Estado: indisponível", "Status: unavailable", "Estado: no disponible");
            _notifyIcon.Text = $"{(_cloudMode ? "iWebClassroom Cloud" : "iWebClassroom Server")} · {Text("indisponível", "unavailable", "no disponible")}";
        }
    }

    private static ToolStripMenuItem Item(string text, EventHandler? handler, bool bold = false)
    {
        var item = new ToolStripMenuItem(text);
        if (handler is not null) item.Click += handler;
        if (bold) item.Font = new Font(item.Font, FontStyle.Bold);
        return item;
    }

    private void Open(string path) => Process.Start(new ProcessStartInfo(_secureBaseUrl + path) { UseShellExecute = true });

    private void CopyAddress()
    {
        try { Clipboard.SetText(_secureBaseUrl); } catch (ExternalException) { }
    }

    private void OpenLogs()
    {
        var folder = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
            "iWebClassroom",
            _cloudMode ? "CloudServer" : "Server",
            _cloudMode ? "data" : string.Empty,
            "logs");
        Directory.CreateDirectory(folder);
        Process.Start(new ProcessStartInfo(folder) { UseShellExecute = true });
    }

    private static string ReadCloudBaseUrl()
    {
        try
        {
            using var localMachine = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
            using var key = localMachine.OpenSubKey(@"SOFTWARE\iWebClassroom\CloudServer", writable: false);
            var value = key?.GetValue("PublicBaseUrl") as string;
            if (Uri.TryCreate(value, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps)
            {
                return uri.ToString().TrimEnd('/');
            }
        }
        catch (Exception exception) when (exception is UnauthorizedAccessException or IOException or System.Security.SecurityException)
        {
        }
        return "https://localhost";
    }

    private static string Text(string portuguese, string english, string spanish) =>
        System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName switch
        {
            "en" => english,
            "es" => spanish,
            _ => portuguese
        };

    private static (Icon Icon, IntPtr Handle) CreateLogoIcon()
    {
        var brandedPath = Path.Combine(AppContext.BaseDirectory, "iWebClassroom-mark-1024.png");
        if (File.Exists(brandedPath))
        {
            using var source = new Bitmap(brandedPath);
            using var branded = new Bitmap(32, 32);
            using (var graphics = Graphics.FromImage(branded))
            {
                graphics.Clear(Color.Transparent);
                graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
                graphics.DrawImage(source, new Rectangle(0, 0, 32, 32));
            }

            var brandedHandle = branded.GetHicon();
            return (Icon.FromHandle(brandedHandle), brandedHandle);
        }

        var bitmap = new Bitmap(32, 32);
        using (var graphics = Graphics.FromImage(bitmap))
        using (var outline = new Pen(Color.FromArgb(101, 220, 191), 2.2f))
        using (var check = new Pen(Color.White, 2.6f))
        {
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            graphics.Clear(Color.FromArgb(7, 22, 45));
            var hexagon = new[]
            {
                new PointF(16, 3), new PointF(27, 8), new PointF(27, 23),
                new PointF(16, 29), new PointF(5, 23), new PointF(5, 8)
            };
            graphics.DrawPolygon(outline, hexagon);
            graphics.DrawLines(check, [new PointF(10, 16), new PointF(14.5f, 21), new PointF(23, 11.5f)]);
        }

        var handle = bitmap.GetHicon();
        bitmap.Dispose();
        return (Icon.FromHandle(handle), handle);
    }

    protected override void ExitThreadCore()
    {
        DisposeResources();
        base.ExitThreadCore();
    }

    private void DisposeResources()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _timer.Stop();
        _timer.Dispose();
        _client.Dispose();
        _notifyIcon.Visible = false;
        _notifyIcon.Icon = null;
        _notifyIcon.ContextMenuStrip?.Dispose();
        _notifyIcon.Dispose();
        _icon.Dispose();
        DestroyIcon(_iconHandle);
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool DestroyIcon(IntPtr handle);

    private sealed record HealthResponse(
        string Status,
        string Version,
        DateTimeOffset Utc,
        string? Mode = null,
        string? PublicHostname = null,
        bool? PublicCertificate = null,
        bool? CentralManagementReachable = null,
        DateTimeOffset? LastCentralContactUtc = null);
}
