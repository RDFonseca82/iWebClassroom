using System.Net.Http.Json;
using System.Net.Http.Headers;
using System.Globalization;
using System.Text.Json;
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
        if (isCloud && string.IsNullOrWhiteSpace(schoolIdentifier))
        {
            throw new InvalidOperationException(AgentStrings.SchoolIdentifierRequired);
        }

        serverUri = await _trustBootstrapper.EnsureTrustedAsync(serverUri, enrollmentCode, cancellationToken);
        using var client = new HttpClient { BaseAddress = serverUri, Timeout = TimeSpan.FromSeconds(20) };
        client.DefaultRequestHeaders.AcceptLanguage.Add(new StringWithQualityHeaderValue(CultureInfo.CurrentUICulture.Name));
        if (!isCloud)
        {
            try
            {
                using var health = await client.GetAsync("/health", cancellationToken);
                if (health.IsSuccessStatusCode)
                {
                    using var document = JsonDocument.Parse(await health.Content.ReadAsStreamAsync(cancellationToken));
                    if (document.RootElement.TryGetProperty("mode", out var mode) &&
                        string.Equals(mode.GetString(), "cloud", StringComparison.OrdinalIgnoreCase))
                    {
                        throw new InvalidOperationException(AgentStrings.CloudAgentRequired);
                    }
                }
            }
            catch (JsonException)
            {
                // Continue with the normal enrollment request when an older server
                // does not expose a JSON health payload.
            }
            catch (HttpRequestException)
            {
                // Continue with the normal enrollment request; the server may be
                // using an older health endpoint or a transient network path.
            }
        }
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
            var problemCode = await ReadProblemCodeAsync(response, cancellationToken);
            if (problemCode is not null)
            {
                throw new InvalidOperationException(problemCode switch
                {
                    "school_not_authorized" => AgentStrings.SchoolNotAuthorized,
                    "device_limit_reached" => AgentStrings.DeviceLimitReached,
                    "school_validation_unavailable" => AgentStrings.SchoolValidationUnavailable,
                    _ => AgentStrings.Format(nameof(AgentStrings.EnrollmentFailed), problemCode)
                });
            }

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

    private static async Task<string?> ReadProblemCodeAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        try
        {
            using var document = JsonDocument.Parse(await response.Content.ReadAsStreamAsync(cancellationToken));
            return document.RootElement.TryGetProperty("code", out var code) && code.ValueKind == JsonValueKind.String
                ? code.GetString()
                : null;
        }
        catch (JsonException)
        {
            return null;
        }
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
