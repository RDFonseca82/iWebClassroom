namespace IWebClassroom.Contracts;

public static class DevicePlatforms
{
    public const string Windows = "windows";
    public const string MacOS = "macos";
    public const string IPadOS = "ipados";
    public const string Android = "android";

    public static string? Normalize(string? value)
    {
        var normalized = value?.Trim().ToLowerInvariant().Replace("_", string.Empty).Replace("-", string.Empty);
        return normalized switch
        {
            "windows" or "win" or "win32" or "win64" => Windows,
            "macos" or "mac" or "osx" => MacOS,
            "ipados" or "ipad" => IPadOS,
            "android" => Android,
            _ => null
        };
    }

    public static string? RequiredModule(string platform) => Normalize(platform) switch
    {
        MacOS or IPadOS => LicenseModules.AppleAgents,
        Android => LicenseModules.AndroidAgents,
        _ => null
    };
}

public static class LicenseModules
{
    public const string AppleAgents = "agents-macos-ipados";
    public const string AndroidAgents = "agents-android";
}
