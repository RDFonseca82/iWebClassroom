using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using IWebClassroom.Server.Configuration;
using Microsoft.Extensions.Options;

namespace IWebClassroom.Server.Services;

public sealed class CloudSyncClient(IHttpClientFactory httpClientFactory, IOptionsMonitor<CloudSyncOptions> options)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private readonly object _rateLimitLock = new();
    private DateTimeOffset _retryAfterUtc = DateTimeOffset.MinValue;

    public async Task<CloudAuthResponse> AuthenticateAsync(CloudAuthRequest request, CancellationToken cancellationToken)
    {
        await WaitForRateLimitAsync(cancellationToken);
        var client = CreateClient();
        using var response = await client.PostAsJsonAsync("/api/v1/server/auth", request, JsonOptions, cancellationToken);
        await EnsureSuccessAsync(response, cancellationToken);
        return await response.Content.ReadFromJsonAsync<CloudAuthResponse>(JsonOptions, cancellationToken)
               ?? throw new InvalidOperationException("The cloud returned an empty authentication response.");
    }

    public async Task<CloudSyncResponse> SynchronizeAsync(
        Guid serverId,
        string accessToken,
        CloudSyncRequest request,
        CancellationToken cancellationToken)
    {
        await WaitForRateLimitAsync(cancellationToken);
        var client = CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        client.DefaultRequestHeaders.Add("X-iWebClassroom-Server", serverId.ToString());
        using var response = await client.PostAsJsonAsync("/api/v1/server/sync", request, JsonOptions, cancellationToken);
        await EnsureSuccessAsync(response, cancellationToken);
        return await response.Content.ReadFromJsonAsync<CloudSyncResponse>(JsonOptions, cancellationToken)
               ?? throw new InvalidOperationException("The cloud returned an empty synchronization response.");
    }

    public async Task<CloudAdministratorResponse> AuthenticateAdministratorAsync(
        Guid serverId,
        string accessToken,
        CloudAdministratorLoginRequest request,
        CancellationToken cancellationToken)
    {
        await WaitForRateLimitAsync(cancellationToken);
        var client = CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        client.DefaultRequestHeaders.Add("X-iWebClassroom-Server", serverId.ToString());
        using var response = await client.PostAsJsonAsync("/api/v1/server/admin-auth", request, JsonOptions, cancellationToken);
        await EnsureSuccessAsync(response, cancellationToken);
        return await response.Content.ReadFromJsonAsync<CloudAdministratorResponse>(JsonOptions, cancellationToken)
               ?? throw new InvalidOperationException("The cloud returned an empty administrator authentication response.");
    }

    public async Task<CloudTeacherAccessChallenge> RequestTeacherAccessAsync(
        Guid serverId,
        string accessToken,
        CloudTeacherAccessRequest request,
        CancellationToken cancellationToken)
    {
        await WaitForRateLimitAsync(cancellationToken);
        var client = CreateAuthorizedClient(serverId, accessToken);
        using var response = await client.PostAsJsonAsync("/api/v1/server/teacher-access/request", request, JsonOptions, cancellationToken);
        await EnsureSuccessAsync(response, cancellationToken);
        return await response.Content.ReadFromJsonAsync<CloudTeacherAccessChallenge>(JsonOptions, cancellationToken)
               ?? throw new InvalidOperationException("The cloud returned an empty teacher access response.");
    }

    public async Task<CloudTeacherAccessIdentity> VerifyTeacherAccessAsync(
        Guid serverId,
        string accessToken,
        CloudTeacherAccessVerifyRequest request,
        CancellationToken cancellationToken)
    {
        await WaitForRateLimitAsync(cancellationToken);
        var client = CreateAuthorizedClient(serverId, accessToken);
        using var response = await client.PostAsJsonAsync("/api/v1/server/teacher-access/verify", request, JsonOptions, cancellationToken);
        await EnsureSuccessAsync(response, cancellationToken);
        return await response.Content.ReadFromJsonAsync<CloudTeacherAccessIdentity>(JsonOptions, cancellationToken)
               ?? throw new InvalidOperationException("The cloud returned an empty teacher verification response.");
    }

    public async Task<CloudDirectorySyncResult> SynchronizeDirectoryAsync(
        Guid serverId,
        string accessToken,
        CloudDirectorySyncRequest payload,
        string? etag,
        CancellationToken cancellationToken)
    {
        await WaitForRateLimitAsync(cancellationToken);
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                var client = CreateClient();
                using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/server/directory")
                {
                    Content = JsonContent.Create(payload, options: JsonOptions)
                };
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
                request.Headers.Add("X-iWebClassroom-Server", serverId.ToString());
                if (!string.IsNullOrWhiteSpace(etag))
                {
                    request.Headers.TryAddWithoutValidation("If-None-Match", etag);
                }

                using var response = await client.SendAsync(request, cancellationToken);
                var responseEtag = response.Headers.ETag?.ToString() ?? etag;
                if (response.StatusCode == System.Net.HttpStatusCode.NotModified)
                {
                    return new CloudDirectorySyncResult(null, responseEtag, true);
                }

                await EnsureSuccessAsync(response, cancellationToken);
                var directory = await response.Content.ReadFromJsonAsync<CloudDirectoryResponse>(JsonOptions, cancellationToken)
                                ?? throw new InvalidOperationException("The cloud returned an empty school directory response.");
                return new CloudDirectorySyncResult(directory, responseEtag, false);
            }
            catch (HttpRequestException exception) when (exception is not CloudApiException && attempt < 3)
            {
                await Task.Delay(TimeSpan.FromMilliseconds(attempt * 750), cancellationToken);
            }
            catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested && attempt < 3)
            {
                await Task.Delay(TimeSpan.FromMilliseconds(attempt * 750), cancellationToken);
            }
        }
    }

    public async Task<CloudRoomAllocationResponse> AllocateRoomAsync(
        Guid serverId,
        string accessToken,
        CloudRoomAllocationRequest request,
        CancellationToken cancellationToken)
    {
        ThrowIfRateLimited();
        const int maximumAttempts = 3;
        for (var attempt = 1; attempt <= maximumAttempts; attempt++)
        {
            try
            {
                var client = CreateAuthorizedClient(serverId, accessToken);
                using var response = await client.PostAsJsonAsync(
                    "/api/v1/server/rooms/allocate",
                    request,
                    JsonOptions,
                    cancellationToken);
                await EnsureSuccessAsync(response, cancellationToken);
                var body = await response.Content.ReadAsStringAsync(cancellationToken);
                try
                {
                    return JsonSerializer.Deserialize<CloudRoomAllocationResponse>(body, JsonOptions)
                           ?? throw new HttpRequestException(
                               "The cloud returned an empty room allocation response.",
                               null,
                               response.StatusCode);
                }
                catch (JsonException)
                {
                    throw new HttpRequestException(
                        "The cloud returned a non-JSON room allocation response; the request will be retried.",
                        null,
                        response.StatusCode);
                }
            }
            catch (HttpRequestException exception) when (exception is not CloudApiException && attempt < maximumAttempts)
            {
                await Task.Delay(TimeSpan.FromMilliseconds(500 * attempt), cancellationToken);
            }
            catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested && attempt < maximumAttempts)
            {
                await Task.Delay(TimeSpan.FromMilliseconds(500 * attempt), cancellationToken);
            }
        }

        throw new InvalidOperationException("The cloud room allocation request ended without a response.");
    }

    public async Task<CloudRoomResolveResponse> ResolveRoomAsync(
        Guid serverId,
        string accessToken,
        CloudRoomResolveRequest request,
        CancellationToken cancellationToken)
    {
        ThrowIfRateLimited();
        var client = CreateAuthorizedClient(serverId, accessToken);
        using var response = await client.PostAsJsonAsync("/api/v1/server/rooms/resolve", request, JsonOptions, cancellationToken);
        await EnsureSuccessAsync(response, cancellationToken);
        return await response.Content.ReadFromJsonAsync<CloudRoomResolveResponse>(JsonOptions, cancellationToken)
               ?? throw new InvalidOperationException("The cloud returned an empty room resolution response.");
    }

    public async Task<CloudRoomTicketClaims> RedeemRoomTicketAsync(
        Guid serverId,
        string accessToken,
        CloudRoomTicketRequest request,
        CancellationToken cancellationToken)
    {
        ThrowIfRateLimited();
        var client = CreateAuthorizedClient(serverId, accessToken);
        using var response = await client.PostAsJsonAsync("/api/v1/server/rooms/redeem", request, JsonOptions, cancellationToken);
        await EnsureSuccessAsync(response, cancellationToken);
        return await response.Content.ReadFromJsonAsync<CloudRoomTicketClaims>(JsonOptions, cancellationToken)
               ?? throw new InvalidOperationException("The cloud returned an empty room ticket response.");
    }

    public async Task SendRoomHeartbeatAsync(
        Guid serverId,
        string accessToken,
        CloudRoomHeartbeatRequest request,
        CancellationToken cancellationToken)
    {
        await WaitForRateLimitAsync(cancellationToken);
        const int maximumAttempts = 3;
        for (var attempt = 1; attempt <= maximumAttempts; attempt++)
        {
            try
            {
                var client = CreateAuthorizedClient(serverId, accessToken);
                using var response = await client.PostAsJsonAsync(
                    "/api/v1/server/rooms/heartbeat",
                    request,
                    JsonOptions,
                    cancellationToken);
                await EnsureSuccessAsync(response, cancellationToken);
                return;
            }
            catch (HttpRequestException exception) when (
                exception is not CloudApiException &&
                attempt < maximumAttempts)
            {
                await Task.Delay(TimeSpan.FromMilliseconds(500 * attempt), cancellationToken);
            }
            catch (TaskCanceledException) when (
                !cancellationToken.IsCancellationRequested &&
                attempt < maximumAttempts)
            {
                await Task.Delay(TimeSpan.FromMilliseconds(500 * attempt), cancellationToken);
            }
        }
    }

    public async Task EndRoomAsync(Guid serverId, string accessToken, Guid lessonUid, CancellationToken cancellationToken)
    {
        ThrowIfRateLimited();
        var client = CreateAuthorizedClient(serverId, accessToken);
        using var response = await client.DeleteAsync($"/api/v1/server/rooms/{lessonUid:D}", cancellationToken);
        await EnsureSuccessAsync(response, cancellationToken);
    }

    public async Task UploadLogsAsync(
        Guid serverId,
        string accessToken,
        CloudServerLogUploadRequest request,
        CancellationToken cancellationToken)
    {
        await WaitForRateLimitAsync(cancellationToken);
        var client = CreateAuthorizedClient(serverId, accessToken);
        using var response = await client.PostAsJsonAsync("/api/v1/server/logs", request, JsonOptions, cancellationToken);
        await EnsureSuccessAsync(response, cancellationToken);
    }

    public async Task UploadStatisticsAsync(
        Guid serverId,
        string accessToken,
        CloudUsageStatisticsUploadRequest request,
        CancellationToken cancellationToken)
    {
        await WaitForRateLimitAsync(cancellationToken);
        var client = CreateAuthorizedClient(serverId, accessToken);
        using var response = await client.PostAsJsonAsync("/api/v1/server/statistics", request, JsonOptions, cancellationToken);
        await EnsureSuccessAsync(response, cancellationToken);
    }

    private HttpClient CreateAuthorizedClient(Guid serverId, string accessToken)
    {
        var client = CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        client.DefaultRequestHeaders.Add("X-iWebClassroom-Server", serverId.ToString());
        return client;
    }

    private HttpClient CreateClient()
    {
        var policy = options.CurrentValue;
        if (!Uri.TryCreate(policy.BaseUrl, UriKind.Absolute, out var baseUri) || baseUri.Scheme != Uri.UriSchemeHttps)
        {
            throw new InvalidOperationException("CloudSync:BaseUrl must be an absolute HTTPS address.");
        }

        var client = httpClientFactory.CreateClient(nameof(CloudSyncClient));
        client.BaseAddress = baseUri;
        client.Timeout = TimeSpan.FromSeconds(Math.Clamp(policy.RequestTimeoutSeconds, 5, 120));
        return client;
    }

    private async Task EnsureSuccessAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        if (response.IsSuccessStatusCode)
        {
            return;
        }

        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        string? code = null;
        try
        {
            using var document = JsonDocument.Parse(body);
            var root = document.RootElement;
            body = root.TryGetProperty("message", out var message) ? message.GetString() ?? body : body;
            code = root.TryGetProperty("code", out var errorCode) ? errorCode.GetString() : null;
        }
        catch (JsonException)
        {
            // Keep the plain response body.
        }

        if (response.StatusCode == System.Net.HttpStatusCode.TooManyRequests)
        {
            var retryAfter = response.Headers.RetryAfter?.Delta
                             ?? response.Headers.RetryAfter?.Date - DateTimeOffset.UtcNow
                             ?? TimeSpan.FromMinutes(1);
            var seconds = Math.Clamp((int)Math.Ceiling(retryAfter.TotalSeconds), 5, 900);
            lock (_rateLimitLock)
            {
                var candidate = DateTimeOffset.UtcNow.AddSeconds(seconds);
                if (candidate > _retryAfterUtc)
                {
                    _retryAfterUtc = candidate;
                }
            }

            body = $"Rate limit reached. Retrying after {seconds} seconds.";
            code ??= "rate_limited";
        }

        throw new CloudApiException($"Cloud API returned {(int)response.StatusCode}: {body}", code, response.StatusCode);
    }

    private async Task WaitForRateLimitAsync(CancellationToken cancellationToken)
    {
        TimeSpan delay;
        lock (_rateLimitLock)
        {
            delay = _retryAfterUtc - DateTimeOffset.UtcNow;
        }

        if (delay > TimeSpan.Zero)
        {
            await Task.Delay(delay, cancellationToken);
        }
    }

    private void ThrowIfRateLimited()
    {
        TimeSpan delay;
        lock (_rateLimitLock)
        {
            delay = _retryAfterUtc - DateTimeOffset.UtcNow;
        }

        if (delay <= TimeSpan.Zero)
        {
            return;
        }

        var seconds = Math.Clamp((int)Math.Ceiling(delay.TotalSeconds), 1, 900);
        throw new CloudApiException(
            $"Cloud API rate limit is active. Retry after {seconds} seconds.",
            "rate_limited",
            System.Net.HttpStatusCode.TooManyRequests);
    }
}

public sealed class CloudApiException(string message, string? code, System.Net.HttpStatusCode statusCode)
    : HttpRequestException(message, null, statusCode)
{
    public string? Code { get; } = code;
}

public sealed record CloudDirectorySyncResult(CloudDirectoryResponse? Directory, string? ETag, bool NotModified);
