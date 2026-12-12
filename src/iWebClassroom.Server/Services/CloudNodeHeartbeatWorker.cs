using IWebClassroom.Server.Configuration;
using Microsoft.Extensions.Options;

namespace IWebClassroom.Server.Services;

public sealed class CloudNodeHeartbeatWorker(
    CloudTenantClient client,
    CloudNodeStatusStore status,
    IOptions<CloudNodeOptions> options,
    ILogger<CloudNodeHeartbeatWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.Value.Enabled)
        {
            return;
        }

        await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await client.SendHeartbeatAsync(stoppingToken);
                status.MarkContact();
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception) when (exception is HttpRequestException or InvalidOperationException)
            {
                status.MarkFailure(exception is CloudApiException api && !string.IsNullOrWhiteSpace(api.Code)
                    ? api.Code!
                    : "central_management_unavailable");
                logger.LogWarning(exception, "The Cloud node heartbeat could not reach central management.");
            }

            await Task.Delay(TimeSpan.FromSeconds(30), stoppingToken);
        }
    }
}
