using IWebClassroom.Server.Configuration;
using Microsoft.Extensions.Options;

namespace IWebClassroom.Server.Services;

public sealed class CloudNodeHeartbeatWorker(
    CloudTenantClient client,
    CloudNodeStatusStore status,
    AgentRegistry agents,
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
                await SynchronizeDevicesAsync(stoppingToken);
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

            await Task.Delay(TimeSpan.FromSeconds(15), stoppingToken);
        }
    }

    private async Task SynchronizeDevicesAsync(CancellationToken cancellationToken)
    {
        var groups = agents.List()
            .Where(agent => !agent.IsRoaming && agent.SchoolId.HasValue)
            .GroupBy(agent => agent.SchoolId!.Value);
        foreach (var group in groups)
        {
            var reports = group.Select(agent => new CloudNodeDeviceReport(
                agent.AgentId,
                agent.MachineId,
                agent.DisplayName,
                agent.Platform,
                agent.IsOnline,
                agent.LastSeenUtc)).ToArray();
            var result = await client.SynchronizeDevicesAsync(group.Key, reports, cancellationToken);
            await agents.ApplyAssignmentsAsync(result.Devices.Select(device => new CloudDeviceAssignment(
                device.MachineId,
                device.AssignmentMode,
                device.Role,
                device.ClassroomCode,
                device.SharedZone)).ToArray(), cancellationToken);
        }
    }
}
