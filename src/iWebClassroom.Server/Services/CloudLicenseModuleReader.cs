using System.Globalization;
using System.Text.Json;

namespace IWebClassroom.Server.Services;

internal static class CloudLicenseModuleReader
{
    public static bool IsEnabled(JsonElement license, string moduleCode, DateTimeOffset now) =>
        FindEnabled(license, Normalize(moduleCode), now, 0);

    private static bool FindEnabled(JsonElement element, string moduleCode, DateTimeOffset now, int depth)
    {
        if (depth > 8)
        {
            return false;
        }

        if (element.ValueKind == JsonValueKind.Array)
        {
            return element.EnumerateArray().Any(item =>
                IsModuleObject(item, moduleCode, now) || FindEnabled(item, moduleCode, now, depth + 1));
        }

        if (element.ValueKind != JsonValueKind.Object)
        {
            return false;
        }

        if (IsModuleObject(element, moduleCode, now))
        {
            return true;
        }

        foreach (var property in element.EnumerateObject())
        {
            if (MatchesModule(property.Name, moduleCode) && IsActiveValue(property.Value, now))
            {
                return true;
            }

            if (property.Value.ValueKind is JsonValueKind.Object or JsonValueKind.Array &&
                FindEnabled(property.Value, moduleCode, now, depth + 1))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsModuleObject(JsonElement element, string moduleCode, DateTimeOffset now)
    {
        if (element.ValueKind != JsonValueKind.Object)
        {
            return false;
        }

        var identifier = ReadString(element, "code", "key", "slug", "module", "module_code", "name");
        return identifier is not null && MatchesModule(identifier, moduleCode) && IsActiveValue(element, now);
    }

    private static bool IsActiveValue(JsonElement value, DateTimeOffset now)
    {
        switch (value.ValueKind)
        {
            case JsonValueKind.True:
                return true;
            case JsonValueKind.False:
            case JsonValueKind.Null:
            case JsonValueKind.Undefined:
                return false;
            case JsonValueKind.Number:
                return value.TryGetInt64(out var number) && number > 0;
            case JsonValueKind.String:
                return IsActiveText(value.GetString());
            case JsonValueKind.Object:
                if (IsExpired(value, now))
                {
                    return false;
                }

                var explicitState = ReadProperty(value, "active", "enabled", "included", "is_active", "is_enabled");
                if (explicitState is { } state)
                {
                    return IsActiveValue(state, now);
                }

                var status = ReadString(value, "status", "state");
                return status is not null && IsActiveText(status);
            default:
                return false;
        }
    }

    private static bool IsExpired(JsonElement value, DateTimeOffset now)
    {
        var expiry = ReadString(value, "valid_until", "expires_at", "expires_at_utc", "end_date", "ends_at");
        return expiry is not null &&
               DateTimeOffset.TryParse(expiry, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var parsed) &&
               parsed <= now;
    }

    private static bool IsActiveText(string? value) => value?.Trim().ToLowerInvariant() is
        "true" or "1" or "active" or "enabled" or "included" or "valid";

    private static bool MatchesModule(string value, string moduleCode)
    {
        var normalized = Normalize(value);
        if (normalized == moduleCode)
        {
            return true;
        }

        return moduleCode switch
        {
            "agentsmacosipados" => normalized is "macosipados" or "appleagents" or "agentsapple" or "macos" or "ipados",
            "agentsandroid" => normalized is "android" or "androidagents",
            _ => false
        };
    }

    private static string Normalize(string value) =>
        new(value.Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant).ToArray());

    private static string? ReadString(JsonElement element, params string[] names)
    {
        var value = ReadProperty(element, names);
        return value is { ValueKind: JsonValueKind.String } ? value.Value.GetString() : null;
    }

    private static JsonElement? ReadProperty(JsonElement element, params string[] names)
    {
        var normalizedNames = names.Select(Normalize).ToHashSet(StringComparer.Ordinal);
        foreach (var property in element.EnumerateObject())
        {
            if (normalizedNames.Contains(Normalize(property.Name)))
            {
                return property.Value;
            }
        }

        return null;
    }
}
