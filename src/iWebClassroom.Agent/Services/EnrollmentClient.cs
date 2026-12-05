using System.Net.Http.Json;
using System.Net.Http.Headers;
using System.Globalization;
using IWebClassroom.Agent.Configuration;
using IWebClassroom.Agent.Localization;
using IWebClassroom.Contracts;

namespace IWebClassroom.Agent.Services;

public sealed class EnrollmentClient
{
    private readonly ServerTrustBootstrapper _trustBootstrapper = new();

    public async Task<AgentSettings> EnrollAsync(
        Uri serverUri,
        string enrollmentCode,
        string displayName,
        AgentRole role,
        string classroomId,
        bool isShared,
        string? schoolIdentifier,
        bool isCloud,
        CancellationToken cancellationToken)
    {
        serverUri = await _trustBootstrapper.EnsureTrustedAsync(serverUri, enrollmentCode, cancellationToken);
        using var client = new HttpClient { BaseAddress = serverUri, Timeout = TimeSpan.FromSeconds(20) };
        client.DefaultRequestHeaders.AcceptLanguage.Add(new StringWithQualityHeaderValue(CultureInfo.CurrentUICulture.Name));
        var request = new EnrollmentRequest(
            MachineIdentity.Get(),
            displayName,
            role,
            classroomId,
            enrollmentCode,
            isShared,
            DevicePlatforms.Windows,
            SchoolIdentifier: schoolIdentifier);
        using var response = await client.PostAsJsonAsync("/api/v1/enrollment", request, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            throw new InvalidOperationException(response.StatusCode switch
            {
                System.Net.HttpStatusCode.Unauthorized => AgentStrings.EnrollmentInvalid,
                System.Net.HttpStatusCode.ServiceUnavailable => AgentStrings.EnrollmentUnavailable,
                _ => AgentStrings.Format(nameof(AgentStrings.EnrollmentFailed), (int)response.StatusCode)
            });
        }

        var enrollment = await response.Content.ReadFromJsonAsync<EnrollmentResponse>(cancellationToken)
                         ?? throw new InvalidOperationException(AgentStrings.EmptyEnrollmentResponse);
        return new AgentSettings(
            serverUri.ToString().TrimEnd('/'),
            enrollment.AgentId,
            enrollment.AgentToken,
            displayName,
            role,
            classroomId,
            isShared,
            schoolIdentifier,
            isCloud);
    }

    public async Task<AgentSummary> GetProfileAsync(AgentSettings settings, CancellationToken cancellationToken)
    {
        using var client = new HttpClient
        {
            BaseAddress = new Uri(settings.ServerUrl),
            Timeout = TimeSpan.FromSeconds(20)
        };
        client.DefaultRequestHeaders.Add(HubProtocol.AgentIdHeader, settings.AgentId.ToString());
        client.DefaultRequestHeaders.Add(HubProtocol.AgentTokenHeader, settings.AgentToken);
        using var response = await client.GetAsync("/api/v1/agent/profile", cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            throw new InvalidOperationException(AgentStrings.Format(nameof(AgentStrings.EnrollmentFailed), (int)response.StatusCode));
        }

        return await response.Content.ReadFromJsonAsync<AgentSummary>(cancellationToken)
               ?? throw new InvalidOperationException(AgentStrings.EmptyEnrollmentResponse);
    }

    public async Task UpdateCapabilitiesAsync(AgentSettings settings, CancellationToken cancellationToken)
    {
        var displays = System.Windows.Forms.Screen.AllScreens
            .Select((screen, index) => new DisplayDescriptor(
                index,
                string.IsNullOrWhiteSpace(screen.DeviceName) ? $"Display {index + 1}" : screen.DeviceName,
                screen.Bounds.Width,
                screen.Bounds.Height,
                screen.Primary))
            .ToArray();
        using var client = new HttpClient
        {
            BaseAddress = new Uri(settings.ServerUrl),
            Timeout = TimeSpan.FromSeconds(20)
        };
        client.DefaultRequestHeaders.Add(HubProtocol.AgentIdHeader, settings.AgentId.ToString());
        client.DefaultRequestHeaders.Add(HubProtocol.AgentTokenHeader, settings.AgentToken);
        using var response = await client.PutAsJsonAsync(
            "/api/v1/agent/capabilities",
            new AgentCapabilitiesRequest(
                displays,
                Environment.MachineName,
                typeof(EnrollmentClient).Assembly.GetName().Version?.ToString(),
                DevicePlatforms.Windows,
                [
                    "show_message", "launch_application", "screen_share", "receive_screen",
                    "student_view", "blackout", "show_media", "self_update", "teacher_console"
                ]),
            cancellationToken);
        response.EnsureSuccessStatusCode();
    }
}
