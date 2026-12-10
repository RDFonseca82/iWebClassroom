using System.Security;
using Microsoft.Win32;

namespace IWebClassroom.Server.Configuration;

public static class ServerInstallerPreferences
{
    public static void Apply(ConfigurationManager configuration, bool cloudMode)
    {
        if (!cloudMode)
        {
            return;
        }

        var hostname = Read("PublicHostname");
        var baseUrl = Read("PublicBaseUrl");
        var thumbprint = Read("CertificateThumbprint");
        var acmeEmail = Read("AcmeEmail");
        var acmeEnabled = ReadDword("AcmeEnabled", defaultValue: true);
        configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["CloudNode:Enabled"] = "true",
            ["CloudNode:PublicHostname"] = hostname,
            ["CloudNode:PublicBaseUrl"] = string.IsNullOrWhiteSpace(baseUrl) && !string.IsNullOrWhiteSpace(hostname)
                ? $"https://{hostname}"
                : baseUrl,
            ["CloudNode:CertificateThumbprint"] = thumbprint,
            ["CloudNode:AcmeEnabled"] = acmeEnabled.ToString(),
            ["CloudNode:AcmeEmail"] = acmeEmail,
            ["CloudSync:Enabled"] = "false",
            ["Classroom:DataDirectory"] = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
                "iWebClassroom", "CloudServer", "data")
        });
    }

    private static string? Read(string name)
    {
        try
        {
            using var localMachine = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
            using var key = localMachine.OpenSubKey(@"SOFTWARE\iWebClassroom\CloudServer", writable: false);
            return key?.GetValue(name) as string;
        }
        catch (Exception exception) when (exception is SecurityException or UnauthorizedAccessException or IOException)
        {
            return null;
        }
    }

    private static bool ReadDword(string name, bool defaultValue)
    {
        try
        {
            using var localMachine = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
            using var key = localMachine.OpenSubKey(@"SOFTWARE\iWebClassroom\CloudServer", writable: false);
            return key?.GetValue(name) is int value ? value != 0 : defaultValue;
        }
        catch (Exception exception) when (exception is SecurityException or UnauthorizedAccessException or IOException)
        {
            return defaultValue;
        }
    }
}
