using System.Collections.Concurrent;
using IWebClassroom.Contracts;
using IWebClassroom.Server.Configuration;
using IWebClassroom.Server.Services;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Options;

namespace IWebClassroom.Server.Hubs;

public sealed class ClassroomHub(
    AgentRegistry registry,
    LessonRegistry lessons,
    StudentScreenStore studentScreens,
    ServerMaintenanceState maintenance,
    CloudLicenseStore licenseStore,
    IOptions<CloudNodeOptions> cloudNode,
    IOptionsMonitor<ClassroomOptions> options,
    ILogger<ClassroomHub> logger) : Hub
{
    private static readonly ConcurrentDictionary<string, long> LastFrameTicks = new(StringComparer.Ordinal);

    public override async Task OnConnectedAsync()
    {
        if (maintenance.IsUpdateDrain)
        {
            Context.Abort();
            return;
        }

        var httpContext = Context.GetHttpContext();
        var idValue = httpContext?.Request.Headers[HubProtocol.AgentIdHeader].ToString();
        var token = httpContext?.Request.Headers[HubProtocol.AgentTokenHeader].ToString();

        if (!Guid.TryParse(idValue, out var agentId) || !registry.TryAuthenticate(agentId, token, out var agent) || agent is null)
        {
            Context.Abort();
            return;
        }

        if (!cloudNode.Value.Enabled &&
            agent.Platform == AgentPlatforms.Android &&
            !licenseStore.AllowsModule("agents-android"))
        {
            logger.LogWarning("Android agent {AgentId} was refused because the agents-android module is not licensed.", agentId);
            Context.Abort();
            return;
        }

        if (maintenance.IsUpdateDrain)
        {
            Context.Abort();
            return;
        }

        await registry.AttachConnectionAsync(agentId, Context.ConnectionId, Context.ConnectionAborted);
        if (maintenance.IsUpdateDrain)
        {
            await registry.DetachConnectionAsync(Context.ConnectionId, CancellationToken.None);
            Context.Abort();
            return;
        }
        await Groups.AddToGroupAsync(Context.ConnectionId, AgentGroup(agentId), Context.ConnectionAborted);
        if (lessons.TryGetForAgent(agent, out var lesson))
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, LessonGroup(lesson!.LessonId), Context.ConnectionAborted);
            var cleanupKinds = new List<ClassroomCommandKind>();
            if (!string.Equals(lesson.ActivePresentation, "blackout", StringComparison.Ordinal))
            {
                cleanupKinds.Add(ClassroomCommandKind.StopBlackout);
            }
            if (!string.Equals(lesson.ActivePresentation, "media", StringComparison.Ordinal))
            {
                cleanupKinds.Add(ClassroomCommandKind.StopMedia);
            }
            if (lesson.ActivePresentation is not ("student-view" or "student-share"))
            {
                cleanupKinds.Add(ClassroomCommandKind.StopStudentView);
            }
            if (agent.AgentId == lesson.TeacherAgentId &&
                !string.Equals(lesson.ActivePresentation, "screen-share", StringComparison.Ordinal))
            {
                cleanupKinds.Add(ClassroomCommandKind.StopScreenShare);
            }
            foreach (var kind in cleanupKinds)
            {
                var cleanup = new ClassroomCommand(
                    Guid.NewGuid(),
                    kind,
                    System.Text.Json.JsonSerializer.SerializeToElement(new { }),
                    DateTimeOffset.UtcNow);
                await Clients.Caller.SendAsync(HubProtocol.ReceiveCommand, cleanup, Context.ConnectionAborted);
            }
            if (lesson.ActivePresentation is not ("screen-share" or "student-share"))
            {
                await Clients.Caller.SendAsync(HubProtocol.ScreenStopped, Context.ConnectionAborted);
            }
        }

        logger.LogInformation("Agent {AgentId} connected as {Role} with default room {ClassroomId}.", agentId, agent.Role, agent.ClassroomId);
        await base.OnConnectedAsync();
    }

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        LastFrameTicks.TryRemove(Context.ConnectionId, out _);
        if (registry.TryGetByConnection(Context.ConnectionId, out var disconnected) && disconnected is not null)
        {
            studentScreens.Remove(disconnected.AgentId);
        }
        await registry.DetachConnectionAsync(Context.ConnectionId, CancellationToken.None);
        await base.OnDisconnectedAsync(exception);
    }

    public async Task PublishScreenFrame(byte[] jpegFrame, IReadOnlyCollection<Guid> viewerAgentIds)
    {
        if (!registry.TryGetByConnection(Context.ConnectionId, out var agent) ||
            agent is null ||
            !lessons.TryGetForAgent(agent, out var lesson) ||
            lesson!.TeacherAgentId != agent.AgentId)
        {
            throw new HubException("Only the teacher of an active lesson can publish a screen.");
        }

        if (jpegFrame.Length == 0 || jpegFrame.Length > options.CurrentValue.MaximumFrameBytes)
        {
            throw new HubException("The screen frame has an invalid size.");
        }

        var now = Environment.TickCount64;
        var previous = LastFrameTicks.GetOrAdd(Context.ConnectionId, 0);
        if (now - previous < options.CurrentValue.MinimumFrameIntervalMilliseconds)
        {
            return;
        }

        LastFrameTicks[Context.ConnectionId] = now;
        var viewers = viewerAgentIds.Distinct()
            .Where(agentId => agentId != agent.AgentId && lesson.MemberAgentIds.Contains(agentId))
            .Take(200)
            .Select(AgentGroup)
            .ToArray();
        if (viewers.Length == 0)
        {
            return;
        }
        await Clients.Groups(viewers)
            .SendAsync(HubProtocol.ScreenFrame, jpegFrame, Context.ConnectionAborted);
    }

    public async Task PublishScreenStopped(IReadOnlyCollection<Guid> viewerAgentIds)
    {
        if (!registry.TryGetByConnection(Context.ConnectionId, out var agent) || agent is null)
        {
            throw new HubException("Only the teacher of an active lesson can stop a screen share.");
        }

        if (!lessons.TryGetForAgent(agent, out var lesson))
        {
            // Ending or expiring a lesson first removes it from the registry and then asks the
            // teacher agent to stop its local capture. The viewers have already received the
            // ScreenStopped event, so this late acknowledgement is a valid idempotent no-op.
            logger.LogDebug(
                "Ignoring a late screen-stop acknowledgement from agent {AgentId} because its lesson has already ended.",
                agent.AgentId);
            return;
        }

        if (lesson!.TeacherAgentId != agent.AgentId)
        {
            throw new HubException("Only the teacher of an active lesson can stop a screen share.");
        }

        var viewers = viewerAgentIds.Distinct()
            .Where(agentId => agentId != agent.AgentId && lesson.MemberAgentIds.Contains(agentId))
            .Take(200)
            .Select(AgentGroup)
            .ToArray();
        await Clients.Groups(viewers)
            .SendAsync(HubProtocol.ScreenStopped, Context.ConnectionAborted);
    }

    public async Task PublishStudentScreenFrame(byte[] jpegFrame, IReadOnlyCollection<Guid> viewerAgentIds)
    {
        if (!registry.TryGetByConnection(Context.ConnectionId, out var agent) || agent is null ||
            agent.Role != AgentRole.Student || !lessons.TryGetForAgent(agent, out var lesson) ||
            !studentScreens.TryAuthorizePublish(lesson!.LessonId, agent.AgentId, viewerAgentIds, out var authorizedViewerIds) ||
            jpegFrame.Length == 0 || jpegFrame.Length > options.CurrentValue.MaximumFrameBytes)
        {
            throw new HubException("Only a student in an active lesson can publish a monitor preview.");
        }

        var now = Environment.TickCount64;
        var previous = LastFrameTicks.GetOrAdd(Context.ConnectionId, 0);
        if (now - previous < options.CurrentValue.MinimumFrameIntervalMilliseconds)
        {
            return;
        }

        LastFrameTicks[Context.ConnectionId] = now;
        studentScreens.Update(lesson.LessonId, agent.AgentId, jpegFrame);

        var viewers = authorizedViewerIds.Distinct()
            .Where(agentId => agentId != agent.AgentId && lesson.MemberAgentIds.Contains(agentId))
            .Take(200)
            .Select(AgentGroup)
            .ToArray();
        if (viewers.Length > 0)
        {
            await Clients.Groups(viewers)
                .SendAsync(HubProtocol.ScreenFrame, jpegFrame, Context.ConnectionAborted);
        }
    }

    // Low-bandwidth previews are published continuously while a lesson is active. Unlike
    // on-demand student viewing, this does not require a short-lived viewing lease.
    public async Task PublishStudentThumbnail(byte[] jpegFrame)
    {
        if (!registry.TryGetByConnection(Context.ConnectionId, out var agent) || agent is null ||
            agent.Role != AgentRole.Student || !lessons.TryGetForAgent(agent, out var lesson) ||
            !lesson!.MemberAgentIds.Contains(agent.AgentId) ||
            jpegFrame.Length == 0 || jpegFrame.Length > options.CurrentValue.MaximumFrameBytes)
        {
            throw new HubException("Only a student in an active lesson can publish a thumbnail.");
        }

        var now = Environment.TickCount64;
        var key = $"thumbnail:{Context.ConnectionId}";
        var previous = LastFrameTicks.GetOrAdd(key, 0);
        if (now - previous < Math.Max(500, options.CurrentValue.MinimumFrameIntervalMilliseconds))
        {
            return;
        }

        LastFrameTicks[key] = now;
        studentScreens.Update(lesson.LessonId, agent.AgentId, jpegFrame);
    }

    public static string AgentGroup(Guid agentId) => $"agent:{agentId:N}";

    public static string LessonGroup(Guid lessonId) => $"lesson:{lessonId:N}";
}
