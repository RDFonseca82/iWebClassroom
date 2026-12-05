using System.Text.Json;
using System.ComponentModel;
using IWebClassroom.Agent.Security;

namespace IWebClassroom.Agent.Configuration;

public sealed class AgentSettingsStore
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web) { WriteIndented = true };
    private readonly string _path = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
        "iWebClassroom",
        "Agent",
        "agent.json");
    private readonly string _legacyPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "iWebClassroom",
        "agent.json");

    public async Task<AgentSettings> LoadAsync(CancellationToken cancellationToken = default)
    {
        if (File.Exists(_path))
        {
            return Normalize(await LoadFromAsync(_path, machineScope: true, cancellationToken));
        }

        if (!File.Exists(_legacyPath))
        {
            var installedServerUrl = InstallerPreferences.ServerUrl();
            return AgentSettings.Empty with
            {
                ServerUrl = string.IsNullOrWhiteSpace(installedServerUrl)
                    ? AgentSettings.Empty.ServerUrl
                    : installedServerUrl.Trim().TrimEnd('/'),
                SchoolIdentifier = InstallerPreferences.SchoolIdentifier()?.Trim(),
                IsCloud = InstallerPreferences.IsCloud()
            };
        }

        var legacy = await LoadFromAsync(_legacyPath, machineScope: false, cancellationToken);
        if (legacy.AgentId != Guid.Empty)
        {
            try
            {
                await SaveAsync(legacy, cancellationToken);
            }
            catch (UnauthorizedAccessException)
            {
                // The updated MSI creates the shared data directory and its ACLs.
            }
        }

        return Normalize(legacy);
    }

    public async Task SaveAsync(AgentSettings settings, CancellationToken cancellationToken = default)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
        var temporaryPath = $"{_path}.{Guid.NewGuid():N}.tmp";
        await using (var stream = File.Create(temporaryPath))
        {
            var persisted = new PersistedSettings(
                settings.ServerUrl,
                settings.AgentId,
                UserSecretProtector.Protect(settings.AgentToken),
                string.IsNullOrWhiteSpace(settings.DisplayName) ? Environment.MachineName : settings.DisplayName,
                settings.Role,
                settings.ClassroomId,
                settings.IsShared,
                settings.SchoolIdentifier,
                settings.IsCloud);
            await JsonSerializer.SerializeAsync(stream, persisted, JsonOptions, cancellationToken);
        }

        File.Move(temporaryPath, _path, true);
    }

    private static async Task<AgentSettings> LoadFromAsync(string path, bool machineScope, CancellationToken cancellationToken)
    {
        try
        {
            await using var stream = File.OpenRead(path);
            var persisted = await JsonSerializer.DeserializeAsync<PersistedSettings>(stream, JsonOptions, cancellationToken);
            return persisted is null
                ? AgentSettings.Empty
                : new AgentSettings(
                    persisted.ServerUrl,
                    persisted.AgentId,
                    machineScope
                        ? UserSecretProtector.Unprotect(persisted.ProtectedAgentToken)
                        : UserSecretProtector.UnprotectForCurrentUser(persisted.ProtectedAgentToken),
                    persisted.DisplayName,
                    persisted.Role,
                    persisted.ClassroomId,
                    persisted.IsShared,
                    persisted.SchoolIdentifier,
                    persisted.IsCloud);
        }
        catch (Exception exception) when (exception is JsonException or FormatException or Win32Exception or IOException or UnauthorizedAccessException)
        {
            return AgentSettings.Empty;
        }
    }

    private static AgentSettings Normalize(AgentSettings settings)
    {
        var normalized = settings with
        {
            DisplayName = string.IsNullOrWhiteSpace(settings.DisplayName)
                ? Environment.MachineName
                : settings.DisplayName.Trim()
        };
        var deploymentMode = InstallerPreferences.DeploymentMode();
        if (string.IsNullOrWhiteSpace(deploymentMode))
        {
            return normalized;
        }

        var installedServer = InstallerPreferences.ServerUrl()?.Trim().TrimEnd('/');
        var installedSchool = InstallerPreferences.SchoolIdentifier()?.Trim();
        var installedCloudMode = string.Equals(deploymentMode, "Cloud", StringComparison.OrdinalIgnoreCase);
        var deploymentChanged = installedCloudMode != normalized.IsCloud ||
            (!string.IsNullOrWhiteSpace(installedServer) &&
             !string.Equals(installedServer, normalized.ServerUrl.TrimEnd('/'), StringComparison.OrdinalIgnoreCase)) ||
            (installedCloudMode && !string.Equals(installedSchool, normalized.SchoolIdentifier, StringComparison.OrdinalIgnoreCase));

        if (!deploymentChanged)
        {
            return normalized with { IsCloud = installedCloudMode, SchoolIdentifier = installedCloudMode ? installedSchool : null };
        }

        // A Cloud/local conversion or a change of assigned node/school requires a
        // fresh server-issued token. Never reuse an identity in another tenant.
        return normalized with
        {
            ServerUrl = string.IsNullOrWhiteSpace(installedServer) ? normalized.ServerUrl : installedServer,
            AgentId = Guid.Empty,
            AgentToken = string.Empty,
            Role = IWebClassroom.Contracts.AgentRole.Student,
            ClassroomId = "PENDENTE",
            IsShared = false,
            SchoolIdentifier = installedCloudMode ? installedSchool : null,
            IsCloud = installedCloudMode
        };
    }

    private sealed record PersistedSettings(
        string ServerUrl,
        Guid AgentId,
        string ProtectedAgentToken,
        string DisplayName,
        IWebClassroom.Contracts.AgentRole Role,
        string ClassroomId,
        bool IsShared = false,
        string? SchoolIdentifier = null,
        bool IsCloud = false);
}
