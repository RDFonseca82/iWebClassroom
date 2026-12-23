using IWebClassroom.Server.Configuration;
using Microsoft.Extensions.Options;

namespace IWebClassroom.Server.Services;

public sealed class CloudNodeDeviceSyncWorker(
    CloudTenantClient client,
    AgentRegistry agents,
    IOptions<CloudNodeOptions> options,
    ILogger<CloudNodeDeviceSyncWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.Value.Enabled)
        {
            return;
        }

        await Task.Delay(TimeSpan.FromSeconds(3), stoppingToken);
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var schools = agents.List()
                    .Where(agent => !agent.IsRoaming && agent.SchoolId is not null)
                    .GroupBy(agent => agent.SchoolId!.Value);
                foreach (var school in schools)
                {
                    var assignments = await client.SynchronizeDevicesAsync(
                        school.Key,
                        school.Select(agent => new CloudHostedDeviceReport(
                            agent.AgentId,
                            agent.MachineId,
                            agent.DisplayName,
                            agent.ClientPlatform,
                            agent.MachineOnline,
                            agent.LastSeenUtc)).ToArray(),
                        stoppingToken);
                    await agents.ApplyAssignmentsAsync(assignments, stoppingToken, school.Key);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception) when (exception is HttpRequestException or InvalidOperationException)
            {
                logger.LogWarning(exception, "Cloud device approvals could not be synchronized.");
            }

            await Task.Delay(TimeSpan.FromSeconds(10), stoppingToken);
        }
    }
}
