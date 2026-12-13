using System.Net.Http.Json;
using System.Reflection;
using System.Text.Json.Serialization;
using IWebClassroom.Server.Configuration;
using Microsoft.Extensions.Options;

namespace IWebClassroom.Server.Services;

public sealed class CloudTenantClient(
    IHttpClientFactory httpClientFactory,
    IOptions<CloudSyncOptions> cloud,
    IOptions<CloudNodeOptions> node)
{
    public async Task SendHeartbeatAsync(CancellationToken cancellationToken)
    {
        using var response = await Client().PostAsJsonAsync(
            "/api/v1/cloud-node/heartbeat",
            new
            {
                node_hostname = NodeHostname(),
                version = Assembly.GetExecutingAssembly().GetName().Version?.ToString() ?? "0.0.0"
            },
            cancellationToken);
        await EnsureSuccessAsync(response, cancellationToken);
    }

    public async Task<CloudTenantIdentity?> ResolveSchoolAsync(string identifier, CancellationToken cancellationToken)
    {
        var normalized = NormalizeIdentifier(identifier);
        if (normalized.Length is < 4 or > 64 || string.IsNullOrWhiteSpace(node.Value.PublicHostname))
        {
            return null;
        }

        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/cloud-node/schools/resolve")
        {
            Content = JsonContent.Create(new
            {
                school_identifier = normalized,
                node_hostname = node.Value.PublicHostname.Trim().ToLowerInvariant()
            })
        };
        using var response = await Client().SendAsync(request, cancellationToken);
        if (response.StatusCode is System.Net.HttpStatusCode.NotFound or System.Net.HttpStatusCode.Forbidden)
        {
            return null;
        }
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<CloudTenantIdentity>(cancellationToken);
    }

    public async Task<IReadOnlyCollection<CloudDeviceAssignment>> SynchronizeDevicesAsync(
        Guid schoolId,
        IReadOnlyCollection<CloudHostedDeviceReport> devices,
        CancellationToken cancellationToken)
    {
        using var response = await Client().PostAsJsonAsync(
            "/api/v1/cloud-node/devices/sync",
            new
            {
                node_hostname = NodeHostname(),
                school_id = schoolId,
                devices
            },
            cancellationToken);
        await EnsureSuccessAsync(response, cancellationToken);
        var result = await response.Content.ReadFromJsonAsync<CloudHostedDeviceSyncResponse>(cancellationToken);
        return result?.Devices ?? [];
    }

    public async Task<CloudTeacherAccessChallenge> RequestTeacherAccessAsync(
        CloudTeacherAccessRequest request,
        CancellationToken cancellationToken)
    {
        using var response = await Client().PostAsJsonAsync(
            "/api/v1/cloud-node/teacher-access/request",
            new { email = request.Email, locale = request.Locale, node_hostname = NodeHostname() },
            cancellationToken);
        await EnsureSuccessAsync(response, cancellationToken);
        return await response.Content.ReadFromJsonAsync<CloudTeacherAccessChallenge>(cancellationToken)
               ?? throw new InvalidOperationException("The Cloud teacher access response was empty.");
    }

    public async Task<CloudTeacherAccessIdentity> VerifyTeacherAccessAsync(
        CloudTeacherAccessVerifyRequest request,
        CancellationToken cancellationToken)
    {
        using var response = await Client().PostAsJsonAsync(
            "/api/v1/cloud-node/teacher-access/verify",
            new { email = request.Email, code = request.Code, node_hostname = NodeHostname() },
            cancellationToken);
        await EnsureSuccessAsync(response, cancellationToken);
        return await response.Content.ReadFromJsonAsync<CloudTeacherAccessIdentity>(cancellationToken)
               ?? throw new InvalidOperationException("The Cloud teacher identity response was empty.");
    }

    private HttpClient Client()
    {
        var client = httpClientFactory.CreateClient(nameof(CloudTenantClient));
        client.BaseAddress = new Uri(cloud.Value.BaseUrl.TrimEnd('/'));
        client.Timeout = TimeSpan.FromSeconds(Math.Clamp(cloud.Value.RequestTimeoutSeconds, 5, 120));
        client.DefaultRequestHeaders.Accept.ParseAdd("application/json");
        return client;
    }

    private string NodeHostname() => node.Value.PublicHostname.Trim().ToLowerInvariant();

    public static string NormalizeIdentifier(string value) =>
        new string(value.Trim().Where(character => char.IsLetterOrDigit(character)).ToArray()).ToUpperInvariant();

    private static async Task EnsureSuccessAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        if (response.IsSuccessStatusCode)
        {
            return;
        }

        CloudApiProblem? problem = null;
        try
        {
            problem = await response.Content.ReadFromJsonAsync<CloudApiProblem>(cancellationToken);
        }
        catch (System.Text.Json.JsonException)
        {
            // Proxies can return HTML error pages. Preserve the HTTP status without
            // replacing it with a misleading JSON deserialization exception.
        }

        throw new CloudApiException(
            problem?.Message ?? $"Cloud API returned {(int)response.StatusCode}.",
            problem?.Code,
            response.StatusCode);
    }

    private sealed record CloudApiProblem(
        [property: JsonPropertyName("code")] string? Code,
        [property: JsonPropertyName("message")] string? Message);
}

public sealed record CloudTenantIdentity(
    [property: JsonPropertyName("school_id")] Guid SchoolId,
    [property: JsonPropertyName("school_identifier")] string SchoolIdentifier,
    [property: JsonPropertyName("school_name")] string SchoolName,
    [property: JsonPropertyName("max_devices")] int? MaxDevices,
    [property: JsonPropertyName("android_agents_allowed")] bool AndroidAgentsAllowed = false,
    [property: JsonPropertyName("apple_agents_allowed")] bool AppleAgentsAllowed = false);

public sealed record CloudHostedDeviceReport(
    [property: JsonPropertyName("agent_id")] Guid AgentId,
    [property: JsonPropertyName("machine_id")] string MachineId,
    [property: JsonPropertyName("computer_name")] string ComputerName,
    [property: JsonPropertyName("client_platform")] string ClientPlatform,
    [property: JsonPropertyName("is_online")] bool IsOnline,
    [property: JsonPropertyName("last_seen_at_utc")] DateTimeOffset LastSeenAtUtc);

public sealed record CloudHostedDeviceSyncResponse(
    [property: JsonPropertyName("devices")] IReadOnlyCollection<CloudDeviceAssignment> Devices);
