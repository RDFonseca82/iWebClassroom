using System.Collections.Concurrent;

namespace IWebClassroom.Server.Services;

public sealed class AcmeHttpChallengeStore
{
    private readonly ConcurrentDictionary<string, ChallengeEntry> _entries = new(StringComparer.Ordinal);

    public void Set(string token, string keyAuthorization, TimeSpan lifetime)
    {
        if (!IsValidToken(token) || string.IsNullOrWhiteSpace(keyAuthorization))
        {
            throw new ArgumentException("The ACME HTTP-01 challenge is invalid.");
        }

        _entries[token] = new ChallengeEntry(
            keyAuthorization,
            DateTimeOffset.UtcNow.Add(lifetime));
    }

    public bool TryGet(string token, out string keyAuthorization)
    {
        keyAuthorization = string.Empty;
        if (!IsValidToken(token) || !_entries.TryGetValue(token, out var entry))
        {
            return false;
        }

        if (entry.ExpiresAtUtc <= DateTimeOffset.UtcNow)
        {
            _entries.TryRemove(token, out _);
            return false;
        }

        keyAuthorization = entry.KeyAuthorization;
        return true;
    }

    public void Remove(string token) => _entries.TryRemove(token, out _);

    private static bool IsValidToken(string token) =>
        token is { Length: >= 8 and <= 256 } &&
        token.All(character => char.IsAsciiLetterOrDigit(character) || character is '-' or '_');

    private sealed record ChallengeEntry(string KeyAuthorization, DateTimeOffset ExpiresAtUtc);
}
