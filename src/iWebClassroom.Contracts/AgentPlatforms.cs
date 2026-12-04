namespace IWebClassroom.Contracts;

public static class AgentPlatforms
{
    public const string Windows = "windows";
    public const string MacOs = "macos";
    public const string Ipados = "ipados";
    public const string Android = "android";

    public static bool IsSupported(string? value) =>
        value is Windows or MacOs or Ipados or Android;

    public static string Normalize(string? value) =>
        value?.Trim().ToLowerInvariant() switch
        {
            MacOs => MacOs,
            Ipados => Ipados,
            Android => Android,
            _ => Windows
        };
}
