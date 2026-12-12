using System.Collections.Concurrent;
using System.Security.Cryptography;
using IWebClassroom.Contracts;
using IWebClassroom.Server.Configuration;
using IWebClassroom.Server.Security;
using Microsoft.Extensions.Options;

namespace IWebClassroom.Server.Services;

public sealed class TeacherSessionService(CloudDirectoryStore directory, IOptions<CloudNodeOptions> cloudNode)
{
    public const string HeaderName = HubProtocol.TeacherSessionHeader;
    private static readonly TimeSpan Lifetime = TimeSpan.FromHours(8);
    private static readonly TimeSpan OnlineWindow = TimeSpan.FromSeconds(75);
    private readonly ConcurrentDictionary<string, Session> _sessions = new(StringComparer.Ordinal);

    public TeacherSessionResponse Create(CloudTeacherAccessIdentity teacher)
    {
        var token = Convert.ToBase64String(RandomNumberGenerator.GetBytes(48));
        var now = DateTimeOffset.UtcNow;
        var session = new Session(
            SecretComparer.Hash(token),
            teacher.Id,
            teacher.Name,
            teacher.Email,
            teacher.SchoolId,
            teacher.SchoolIdentifier,
            now.Add(Lifetime),
            now);
        _sessions[token] = session;
        Cleanup(now);
        return new TeacherSessionResponse(token, teacher.Id, teacher.Name, session.ExpiresAtUtc);
    }

    public bool TryGet(string? token, out TeacherIdentity? teacher)
    {
        teacher = null;
        if (string.IsNullOrWhiteSpace(token) || !_sessions.TryGetValue(token, out var session))
        {
            return false;
        }

        var now = DateTimeOffset.UtcNow;
        if (session.ExpiresAtUtc <= now || !SecretComparer.Equals(SecretComparer.Hash(token), session.TokenHash))
        {
            _sessions.TryRemove(token, out _);
            return false;
        }

        if (!cloudNode.Value.Enabled &&
            !session.TeacherId.StartsWith("agent:", StringComparison.Ordinal) &&
            !directory.Current.Teachers.Any(item => item.Id == session.TeacherId))
        {
            _sessions.TryRemove(token, out _);
            return false;
        }

        _sessions[token] = session with { LastSeenUtc = now };
        teacher = new TeacherIdentity(
            session.TeacherId,
            session.TeacherName,
            session.TeacherEmail,
            session.SchoolId,
            session.SchoolIdentifier);
        return true;
    }

    public bool IsOnline(string teacherId, DateTimeOffset now) =>
        _sessions.Values.Any(session =>
            session.TeacherId == teacherId &&
            session.ExpiresAtUtc > now &&
            session.LastSeenUtc >= now.Subtract(OnlineWindow));

    public void Revoke(string? token)
    {
        if (string.IsNullOrWhiteSpace(token) || token.Length > 128)
        {
            return;
        }

        if (_sessions.TryGetValue(token, out var session) &&
            SecretComparer.Equals(SecretComparer.Hash(token), session.TokenHash))
        {
            _sessions.TryRemove(token, out _);
        }
    }

    private void Cleanup(DateTimeOffset now)
    {
        foreach (var item in _sessions.Where(item => item.Value.ExpiresAtUtc <= now))
        {
            _sessions.TryRemove(item.Key, out _);
        }
    }

    private sealed record Session(
        string TokenHash,
        string TeacherId,
        string TeacherName,
        string TeacherEmail,
        Guid? SchoolId,
        string? SchoolIdentifier,
        DateTimeOffset ExpiresAtUtc,
        DateTimeOffset LastSeenUtc);
}
