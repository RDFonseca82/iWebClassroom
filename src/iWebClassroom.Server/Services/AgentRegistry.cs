using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text.Json;
using IWebClassroom.Contracts;
using IWebClassroom.Server.Configuration;
using IWebClassroom.Server.Security;
using Microsoft.Extensions.Options;

namespace IWebClassroom.Server.Services;

public sealed class AgentRegistry(
    IOptions<ClassroomOptions> options,
    IWebHostEnvironment environment,
    CloudLicenseStore licenseStore,
    ILogger<AgentRegistry> logger)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true
    };

    private readonly ConcurrentDictionary<Guid, PersistedAgent> _agents = new();
    private readonly ConcurrentDictionary<string, Guid> _connections = new(StringComparer.Ordinal);
    private readonly SemaphoreSlim _persistenceLock = new(1, 1);
    private readonly string _filePath = ResolvePath(environment.ContentRootPath, options.Value.DataDirectory, "agents.json");

    public async Task InitializeAsync(CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_filePath)!);
        if (!File.Exists(_filePath))
        {
            return;
        }

        try
        {
            await using var stream = File.OpenRead(_filePath);
            var agents = await JsonSerializer.DeserializeAsync<List<PersistedAgent>>(stream, JsonOptions, cancellationToken)
                         ?? [];
            foreach (var agent in agents)
            {
                _agents[agent.AgentId] = agent with { IsOnline = false };
            }
        }
        catch (JsonException exception)
        {
            logger.LogCritical(exception, "The agent registry at {RegistryPath} is not valid JSON.", _filePath);
            throw;
        }
    }

    public async Task<EnrollmentResponse> EnrollAsync(EnrollmentRequest request, CancellationToken cancellationToken)
        => await EnrollCoreAsync(request, false, cancellationToken);

    public async Task<EnrollmentResponse> EnrollRoamingAsync(EnrollmentRequest request, CancellationToken cancellationToken)
        => await EnrollCoreAsync(request, true, cancellationToken);

    private async Task<EnrollmentResponse> EnrollCoreAsync(
        EnrollmentRequest request,
        bool isRoaming,
        CancellationToken cancellationToken)
    {
        var existing = _agents.Values.FirstOrDefault(item =>
            item.IsRoaming == isRoaming &&
            item.SchoolId == request.SchoolId &&
            string.Equals(item.MachineId, request.MachineId, StringComparison.OrdinalIgnoreCase));
        var token = Convert.ToBase64String(RandomNumberGenerator.GetBytes(48));
        var now = DateTimeOffset.UtcNow;
        var clientPlatform = DevicePlatforms.Normalize(request.ClientPlatform) ?? DevicePlatforms.Windows;
        var agent = new PersistedAgent(
            existing?.AgentId ?? Guid.NewGuid(),
            request.MachineId,
            request.DisplayName,
            existing?.Role ?? request.Role,
            existing?.ClassroomId ?? request.ClassroomId,
            existing?.IsShared ?? request.IsShared,
            SecretComparer.Hash(token),
            false,
            now,
            isRoaming,
            existing?.IsAssigned ?? !string.Equals(request.ClassroomId, "PENDENTE", StringComparison.OrdinalIgnoreCase),
            existing?.SharedZone,
            existing?.Displays ?? [],
            existing?.ClientVersion,
            clientPlatform,
            existing?.Capabilities ?? [],
            request.SchoolId,
            request.SchoolIdentifier,
            existing?.IsApproved ?? request.SchoolId is null);

        _agents[agent.AgentId] = agent;
        await PersistAsync(cancellationToken);
        return new EnrollmentResponse(
            agent.AgentId,
            token,
            typeof(AgentRegistry).Assembly.GetName().Version?.ToString() ?? "0.0.0");
    }

    public bool TryAuthenticate(Guid agentId, string? token, out AgentSummary? agent)
    {
        agent = null;
        if (!_agents.TryGetValue(agentId, out var persisted) ||
            string.IsNullOrWhiteSpace(token) ||
            !SecretComparer.Equals(SecretComparer.Hash(token), persisted.TokenHash))
        {
            return false;
        }

        agent = ToSummary(persisted);
        return true;
    }

    public bool TryAuthenticateLicensed(Guid agentId, string? token, out AgentSummary? agent) =>
        TryAuthenticate(agentId, token, out agent) &&
        agent is not null &&
        (agent.SchoolId is not null
            ? agent.IsApproved
            : licenseStore.EvaluateDevicePlatform(agent.ClientPlatform).Allowed);

    public DevicePlatformLicenseDecision EvaluateDevicePlatform(string? platform) =>
        licenseStore.EvaluateDevicePlatform(platform);

    public async Task AttachConnectionAsync(Guid agentId, string connectionId, CancellationToken cancellationToken)
    {
        if (!_agents.TryGetValue(agentId, out var agent))
        {
            return;
        }

        _connections[connectionId] = agentId;
        _agents[agentId] = agent with { IsOnline = true, LastSeenUtc = DateTimeOffset.UtcNow };
        await PersistAsync(cancellationToken);
    }

    public async Task<Guid?> DetachConnectionAsync(string connectionId, CancellationToken cancellationToken)
    {
        if (!_connections.TryRemove(connectionId, out var agentId) || !_agents.TryGetValue(agentId, out var agent))
        {
            return null;
        }

        var stillOnline = _connections.Values.Any(value => value == agentId);
        _agents[agentId] = agent with { IsOnline = stillOnline, LastSeenUtc = DateTimeOffset.UtcNow };
        await PersistAsync(cancellationToken);
        return stillOnline ? null : agentId;
    }

    public bool TryGetByConnection(string connectionId, out AgentSummary? agent)
    {
        agent = null;
        if (!_connections.TryGetValue(connectionId, out var agentId) || !_agents.TryGetValue(agentId, out var persisted))
        {
            return false;
        }

        agent = ToSummary(persisted);
        return true;
    }

    public IReadOnlyCollection<string> GetConnectionIds(Guid agentId) =>
        _connections
            .Where(item => item.Value == agentId)
            .Select(item => item.Key)
            .ToArray();

    public IReadOnlyCollection<AgentSummary> List(Guid? schoolId = null) =>
        _agents.Values
            .Where(item => schoolId is null || item.SchoolId == schoolId)
            .OrderBy(item => item.ClassroomId, StringComparer.OrdinalIgnoreCase)
            .ThenBy(item => item.DisplayName, StringComparer.OrdinalIgnoreCase)
            .Select(ToSummary)
            .ToArray();

    public async Task<bool> UpdateCapabilitiesAsync(
        Guid agentId,
        IReadOnlyCollection<DisplayDescriptor> displays,
        string? displayName,
        string? clientVersion,
        string? clientPlatform,
        IReadOnlyCollection<string>? capabilities,
        CancellationToken cancellationToken)
    {
        if (!_agents.TryGetValue(agentId, out var agent))
        {
            return false;
        }

        var normalized = displays
            .Where(display => display.Index is >= 0 and < 16 && display.Width is > 0 and <= 16384 && display.Height is > 0 and <= 16384)
            .OrderBy(display => display.Index)
            .Take(16)
            .ToArray();
        var normalizedDisplayName = NormalizeDisplayName(displayName, agent.DisplayName);
        var normalizedVersion = string.IsNullOrWhiteSpace(clientVersion)
            ? null
            : clientVersion.Trim().Length <= 50 ? clientVersion.Trim() : null;
        var normalizedPlatform = string.IsNullOrWhiteSpace(clientPlatform)
            ? agent.ClientPlatform
            : DevicePlatforms.Normalize(clientPlatform);
        if (normalizedPlatform is null ||
            agent.SchoolId is null && !licenseStore.EvaluateDevicePlatform(normalizedPlatform).Allowed)
        {
            return false;
        }
        var normalizedCapabilities = (capabilities ?? [])
            .Where(value => !string.IsNullOrWhiteSpace(value))
            .Select(value => value.Trim().ToLowerInvariant())
            .Where(value => value.Length <= 64 &&
                            value.All(character => char.IsAsciiLetterOrDigit(character) || character is '_' or '-'))
            .Distinct(StringComparer.Ordinal)
            .Take(64)
            .ToArray();
        _agents[agentId] = agent with
        {
            DisplayName = normalizedDisplayName,
            Displays = normalized,
            ClientVersion = normalizedVersion,
            ClientPlatform = normalizedPlatform,
            Capabilities = normalizedCapabilities,
            LastSeenUtc = DateTimeOffset.UtcNow
        };
        await PersistAsync(cancellationToken);
        return true;
    }

    private static string NormalizeDisplayName(string? displayName, string fallback)
    {
        if (string.IsNullOrWhiteSpace(displayName))
        {
            return fallback;
        }

        var normalized = displayName.Trim();
        return normalized.Length <= 100 && normalized.All(character => !char.IsControl(character))
            ? normalized
            : fallback;
    }

    public async Task ApplyAssignmentsAsync(
        IReadOnlyCollection<CloudDeviceAssignment>? assignments,
        CancellationToken cancellationToken,
        Guid? schoolId = null)
    {
        if (assignments is null)
        {
            return;
        }

        var byMachine = assignments.ToDictionary(item => item.MachineId, StringComparer.OrdinalIgnoreCase);
        var changed = false;
        foreach (var entry in _agents.ToArray())
        {
            var agent = entry.Value;
            if (agent.IsRoaming ||
                schoolId is not null && agent.SchoolId != schoolId ||
                !byMachine.TryGetValue(agent.MachineId, out var assignment))
            {
                continue;
            }

            var mode = assignment.AssignmentMode.Trim().ToLowerInvariant();
            var isShared = mode == "shared";
            var isAssigned = isShared || mode == "fixed";
            var role = mode == "fixed" && string.Equals(assignment.Role, "teacher", StringComparison.OrdinalIgnoreCase)
                ? AgentRole.Teacher
                : AgentRole.Student;
            var classroom = mode == "fixed" && !string.IsNullOrWhiteSpace(assignment.ClassroomCode)
                ? assignment.ClassroomCode.Trim()
                : isShared ? "PARTILHADO" : "PENDENTE";
            var sharedZone = isShared && !string.IsNullOrWhiteSpace(assignment.SharedZone)
                ? assignment.SharedZone.Trim()
                : null;
            var updated = agent with
            {
                Role = role,
                ClassroomId = classroom,
                IsShared = isShared,
                IsAssigned = isAssigned,
                SharedZone = sharedZone,
                IsApproved = schoolId is null ? agent.IsApproved : assignment.Approved
            };
            if (updated != agent)
            {
                _agents[entry.Key] = updated;
                changed = true;
            }
        }

        if (changed)
        {
            await PersistAsync(cancellationToken);
        }
    }

    public async Task RemoveRoamingAsync(IEnumerable<Guid> agentIds, CancellationToken cancellationToken)
    {
        var changed = false;
        foreach (var agentId in agentIds.Distinct())
        {
            if (_agents.TryGetValue(agentId, out var agent) && agent.IsRoaming)
            {
                changed |= _agents.TryRemove(agentId, out _);
            }
        }

        if (changed)
        {
            await PersistAsync(cancellationToken);
        }
    }

    private async Task PersistAsync(CancellationToken cancellationToken)
    {
        await _persistenceLock.WaitAsync(cancellationToken);
        try
        {
            var temporaryPath = $"{_filePath}.{Guid.NewGuid():N}.tmp";
            await using (var stream = File.Create(temporaryPath))
            {
                await JsonSerializer.SerializeAsync(
                    stream,
                    _agents.Values.Where(item => !item.IsRoaming).OrderBy(item => item.AgentId),
                    JsonOptions,
                    cancellationToken);
            }

            File.Move(temporaryPath, _filePath, true);
        }
        finally
        {
            _persistenceLock.Release();
        }
    }

    private readonly ConcurrentDictionary<Guid, DateTimeOffset> presence = new();

    public void ReportPresence(Guid agentId) => presence[agentId] = DateTimeOffset.UtcNow;

    private AgentSummary ToSummary(PersistedAgent agent) {
        var seen = presence.GetValueOrDefault(agent.AgentId);
        return
        new(agent.AgentId, agent.MachineId, agent.DisplayName, agent.Role, agent.ClassroomId, agent.IsShared, agent.IsOnline, seen > agent.LastSeenUtc ? seen : agent.LastSeenUtc, agent.IsRoaming, agent.IsAssigned, agent.SharedZone, agent.Displays ?? [], agent.ClientVersion, agent.ClientPlatform, agent.Capabilities ?? [], agent.SchoolId, agent.SchoolIdentifier, agent.IsApproved,
            agent.IsOnline || seen > DateTimeOffset.UtcNow.AddSeconds(-90));
    }

    private static string ResolvePath(string root, string configuredPath, string fileName)
    {
        var directory = Path.IsPathRooted(configuredPath)
            ? configuredPath
            : Path.Combine(root, configuredPath);
        return Path.Combine(directory, fileName);
    }

    private sealed record PersistedAgent(
        Guid AgentId,
        string MachineId,
        string DisplayName,
        AgentRole Role,
        string ClassroomId,
        bool IsShared,
        string TokenHash,
        bool IsOnline,
        DateTimeOffset LastSeenUtc,
        bool IsRoaming = false,
        bool IsAssigned = true,
        string? SharedZone = null,
        IReadOnlyCollection<DisplayDescriptor>? Displays = null,
        string? ClientVersion = null,
        string ClientPlatform = DevicePlatforms.Windows,
        IReadOnlyCollection<string>? Capabilities = null,
        Guid? SchoolId = null,
        string? SchoolIdentifier = null,
        bool IsApproved = true);
}
