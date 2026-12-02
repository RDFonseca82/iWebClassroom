using System.Globalization;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using IWebClassroom.Agent.Configuration;
using IWebClassroom.Agent.Localization;
using IWebClassroom.Contracts;

namespace IWebClassroom.Agent.Services;

public sealed class RoomJoinClient
{
    public async Task<LessonSessionSummary?> GetActiveLessonAsync(
        AgentSettings settings,
        CancellationToken cancellationToken)
    {
        using var client = CreateClient(settings);
        using var response = await client.GetAsync("/api/v1/agent/lesson", cancellationToken);
        if (response.StatusCode == System.Net.HttpStatusCode.NoContent ||
            response.StatusCode == System.Net.HttpStatusCode.NotFound)
        {
            return null;
        }
        if (!response.IsSuccessStatusCode)
        {
            throw new HttpRequestException(
                $"Active lesson lookup returned HTTP {(int)response.StatusCode}.",
                null,
                response.StatusCode);
        }

        return await response.Content.ReadFromJsonAsync<LessonSessionSummary>(cancellationToken);
    }

    public async Task<IReadOnlyCollection<LessonDocumentSummary>> GetDocumentsAsync(
        AgentSettings settings,
        Guid lessonId,
        CancellationToken cancellationToken)
    {
        using var client = CreateClient(settings);
        return await client.GetFromJsonAsync<LessonDocumentSummary[]>(
                   $"/api/v1/agent/lessons/{lessonId:D}/documents",
                   cancellationToken)
               ?? [];
    }

    public async Task DownloadDocumentAsync(
        AgentSettings settings,
        Guid lessonId,
        Guid documentId,
        string destinationPath,
        IProgress<int>? progress,
        CancellationToken cancellationToken)
    {
        using var client = CreateClient(settings);
        client.Timeout = TimeSpan.FromMinutes(10);
        using var response = await client.GetAsync(
            $"/api/v1/agent/lessons/{lessonId:D}/documents/{documentId:D}",
            HttpCompletionOption.ResponseHeadersRead,
            cancellationToken);
        response.EnsureSuccessStatusCode();
        var total = response.Content.Headers.ContentLength ?? 0;
        await using var input = await response.Content.ReadAsStreamAsync(cancellationToken);
        await using var output = new FileStream(destinationPath, FileMode.Create, FileAccess.Write, FileShare.None, 81920, true);
        var buffer = new byte[81920];
        long received = 0;
        while (true)
        {
            var count = await input.ReadAsync(buffer, cancellationToken);
            if (count == 0)
            {
                break;
            }
            await output.WriteAsync(buffer.AsMemory(0, count), cancellationToken);
            received += count;
            if (total > 0)
            {
                progress?.Report((int)Math.Clamp(received * 100 / total, 0, 100));
            }
        }
        await output.FlushAsync(cancellationToken);
        progress?.Report(100);
    }

    public async Task UploadDocumentAsync(
        AgentSettings settings,
        Guid lessonId,
        string sourcePath,
        CancellationToken cancellationToken)
    {
        using var client = CreateClient(settings);
        client.Timeout = TimeSpan.FromMinutes(10);
        await using var input = new FileStream(sourcePath, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, true);
        using var file = new StreamContent(input);
        file.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        using var form = new MultipartFormDataContent();
        form.Add(file, "document", Path.GetFileName(sourcePath));
        using var response = await client.PostAsync(
            $"/api/v1/agent/lessons/{lessonId:D}/documents",
            form,
            cancellationToken);
        response.EnsureSuccessStatusCode();
    }

    public async Task<ResolveRoomResponse> ResolveAsync(
        AgentSettings settings,
        string roomCode,
        string studentName,
        CancellationToken cancellationToken)
    {
        using var client = CreateClient(settings);
        using var response = await client.PostAsJsonAsync(
            "/api/v1/rooms/resolve",
            new ResolveRoomRequest(roomCode, studentName),
            cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            throw new InvalidOperationException(await ErrorAsync(response, cancellationToken));
        }

        return await response.Content.ReadFromJsonAsync<ResolveRoomResponse>(cancellationToken)
               ?? throw new InvalidOperationException(AgentStrings.InvalidRoomPin);
    }

    public async Task<RoamingJoinResponse> RoamAsync(
        Uri destination,
        string handoffToken,
        CancellationToken cancellationToken)
    {
        using var client = new HttpClient
        {
            BaseAddress = new Uri(destination.ToString().TrimEnd('/') + "/"),
            Timeout = TimeSpan.FromSeconds(20)
        };
        client.DefaultRequestHeaders.AcceptLanguage.Add(new StringWithQualityHeaderValue(CultureInfo.CurrentUICulture.Name));
        using var response = await client.PostAsJsonAsync(
            "/api/v1/rooms/roam",
            new RoamingJoinRequest(handoffToken, DevicePlatforms.Windows),
            cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            throw new InvalidOperationException(await ErrorAsync(response, cancellationToken));
        }

        return await response.Content.ReadFromJsonAsync<RoamingJoinResponse>(cancellationToken)
               ?? throw new InvalidOperationException(AgentStrings.RoomLookupUnavailable);
    }

    private static HttpClient CreateClient(AgentSettings settings)
    {
        var client = new HttpClient
        {
            BaseAddress = new Uri(settings.ServerUrl.TrimEnd('/') + "/"),
            Timeout = TimeSpan.FromSeconds(15)
        };
        client.DefaultRequestHeaders.Add(HubProtocol.AgentIdHeader, settings.AgentId.ToString());
        client.DefaultRequestHeaders.Add(HubProtocol.AgentTokenHeader, settings.AgentToken);
        client.DefaultRequestHeaders.AcceptLanguage.Add(new StringWithQualityHeaderValue(CultureInfo.CurrentUICulture.Name));
        return client;
    }

    private static async Task<string> ErrorAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        try
        {
            var body = await response.Content.ReadFromJsonAsync<JsonElement>(cancellationToken);
            if (body.TryGetProperty("error", out var error) && !string.IsNullOrWhiteSpace(error.GetString()))
            {
                return error.GetString()!;
            }
            if (body.TryGetProperty("detail", out var detail) && !string.IsNullOrWhiteSpace(detail.GetString()))
            {
                return detail.GetString()!;
            }
        }
        catch (JsonException)
        {
            // Fall back to the localized generic message.
        }

        return response.StatusCode == System.Net.HttpStatusCode.ServiceUnavailable
            ? AgentStrings.RoomLookupUnavailable
            : AgentStrings.InvalidRoomPin;
    }
}
