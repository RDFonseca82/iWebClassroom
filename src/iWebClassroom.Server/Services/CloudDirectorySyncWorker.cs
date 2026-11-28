using IWebClassroom.Server.Configuration;
using Microsoft.Extensions.Options;

namespace IWebClassroom.Server.Services;

public sealed class CloudDirectorySyncWorker(
    CloudSyncService synchronization,
    IOptionsMonitor<CloudSyncOptions> options,
    ILogger<CloudDirectorySyncWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var consecutiveFailures = 0;
        var lastWarningUtc = DateTimeOffset.MinValue;
        await Task.Delay(TimeSpan.FromSeconds(20), stoppingToken);
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                if (options.CurrentValue.Enabled && synchronization.Status().Connected)
                {
                    await synchronization.SynchronizeDirectoryAsync(stoppingToken);
                    if (consecutiveFailures > 0)
                    {
                        logger.LogInformation(
                            "The lightweight school directory synchronization recovered after {FailureCount} failed cycles.",
                            consecutiveFailures);
                        consecutiveFailures = 0;
                    }
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception exception)
            {
                consecutiveFailures++;
                var now = DateTimeOffset.UtcNow;
                if (consecutiveFailures >= 3 && now - lastWarningUtc >= TimeSpan.FromMinutes(10))
                {
                    lastWarningUtc = now;
                    logger.LogWarning(
                        exception,
                        "The lightweight school directory synchronization failed for {FailureCount} consecutive cycles.",
                        consecutiveFailures);
                }
                else
                {
                    logger.LogInformation(
                        exception,
                        "A transient lightweight directory synchronization failure will be retried automatically (cycle {FailureCount}).",
                        consecutiveFailures);
                }
            }

            var seconds = Math.Clamp(options.CurrentValue.DirectoryIntervalSeconds, 20, 60);
            await Task.Delay(TimeSpan.FromSeconds(seconds), stoppingToken);
        }
    }
}
