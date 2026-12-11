using System.Collections.Concurrent;
using System.Security.Cryptography;
using IWebClassroom.Server.Configuration;
using Microsoft.Extensions.Options;

namespace IWebClassroom.Server.Services;

public sealed class LessonMediaStore
{
    private static readonly IReadOnlyDictionary<string, string> AllowedTypes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        ["image/jpeg"] = ".jpg",
        ["image/png"] = ".png",
        ["image/gif"] = ".gif",
        ["image/bmp"] = ".bmp",
        ["image/webp"] = ".webp",
        ["image/tiff"] = ".tif",
        ["video/mp4"] = ".mp4",
        ["video/x-ms-wmv"] = ".wmv",
        ["video/webm"] = ".webm",
        ["video/quicktime"] = ".mov",
        ["application/pdf"] = ".pdf",
        ["application/msword"] = ".doc",
        ["application/vnd.openxmlformats-officedocument.wordprocessingml.document"] = ".docx",
        ["application/vnd.ms-excel"] = ".xls",
        ["application/vnd.openxmlformats-officedocument.spreadsheetml.sheet"] = ".xlsx",
        ["application/vnd.ms-powerpoint"] = ".ppt",
        ["application/vnd.openxmlformats-officedocument.presentationml.presentation"] = ".pptx",
        ["text/plain"] = ".txt",
        ["application/zip"] = ".zip",
        ["application/octet-stream"] = ".bin"
    };

    private readonly ConcurrentDictionary<Guid, LessonMediaEntry> _entries = new();
    private readonly ConcurrentDictionary<Guid, ConcurrentDictionary<Guid, MediaDeliveryState>> _deliveries = new();
    private readonly string _directory;

    public LessonMediaStore(IOptions<ClassroomOptions> options, IWebHostEnvironment environment)
    {
        var dataDirectory = Path.IsPathRooted(options.Value.DataDirectory)
            ? options.Value.DataDirectory
            : Path.Combine(environment.ContentRootPath, options.Value.DataDirectory);
        _directory = Path.Combine(dataDirectory, "lesson-media");
        Directory.CreateDirectory(_directory);
        foreach (var file in Directory.GetFiles(_directory))
        {
            try { File.Delete(file); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }
    }

    public async Task<LessonMediaEntry> CreateAsync(
        Guid lessonId,
        string fileName,
        string contentType,
        Stream content,
        IReadOnlyCollection<Guid> targetAgentIds,
        CancellationToken cancellationToken)
    {
        contentType = contentType.Trim().ToLowerInvariant();
        var candidate = Path.GetExtension(fileName).ToLowerInvariant();
        var allowedExtensions = new HashSet<string>(AllowedTypes.Values, StringComparer.OrdinalIgnoreCase);
        string extension;
        if ((contentType is "application/octet-stream" or "" || !AllowedTypes.TryGetValue(contentType, out _)) &&
            !string.IsNullOrWhiteSpace(candidate) && allowedExtensions.Contains(candidate))
        {
            extension = candidate;
        }
        else if (!AllowedTypes.TryGetValue(contentType, out var mappedExtension))
        {
            if (string.IsNullOrWhiteSpace(candidate) || !allowedExtensions.Contains(candidate))
            {
                throw new InvalidOperationException("Unsupported file type.");
            }
            extension = candidate;
        }
        else
        {
            extension = mappedExtension ?? candidate;
        }

        var id = Guid.NewGuid();
        var path = Path.Combine(_directory, id.ToString("N") + extension);
        try
        {
            await using (var output = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.Read, 81920, true))
            {
                await content.CopyToAsync(output, cancellationToken);
            }

            var length = new FileInfo(path).Length;
            if (length is < 1 or > 100_000_000)
            {
                throw new InvalidOperationException("Media files must contain between 1 byte and 100 MB.");
            }

            await using var hashStream = File.OpenRead(path);
            var hash = Convert.ToHexString(await SHA256.HashDataAsync(hashStream, cancellationToken));
            var entry = new LessonMediaEntry(
                id, lessonId, Path.GetFileName(fileName), contentType, path, hash,
                targetAgentIds.Distinct().ToArray(), DateTimeOffset.UtcNow);
            _entries[id] = entry;
            _deliveries[id] = new ConcurrentDictionary<Guid, MediaDeliveryState>(
                entry.TargetAgentIds.Select(agentId => new KeyValuePair<Guid, MediaDeliveryState>(
                    agentId,
                    new MediaDeliveryState(agentId, "pending", 0, length, null, DateTimeOffset.UtcNow))));
            return entry;
        }
        catch
        {
            try { File.Delete(path); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            throw;
        }
    }

    public bool TryOpen(Guid mediaId, Guid lessonId, Guid agentId, out LessonMediaEntry? entry)
    {
        entry = null;
        if (!_entries.TryGetValue(mediaId, out var candidate) || candidate.LessonId != lessonId ||
            !candidate.TargetAgentIds.Contains(agentId) || !File.Exists(candidate.Path))
        {
            return false;
        }
        entry = candidate;
        return true;
    }

    public bool TryUpdateDelivery(
        Guid mediaId,
        Guid lessonId,
        Guid agentId,
        string status,
        long bytesReceived,
        long totalBytes,
        string? error)
    {
        if (!_entries.TryGetValue(mediaId, out var entry) ||
            entry.LessonId != lessonId ||
            !entry.TargetAgentIds.Contains(agentId) ||
            !_deliveries.TryGetValue(mediaId, out var deliveries))
        {
            return false;
        }

        var fileLength = new FileInfo(entry.Path).Length;
        var normalizedTotal = totalBytes > 0 ? Math.Min(totalBytes, fileLength) : fileLength;
        var normalizedReceived = Math.Clamp(bytesReceived, 0, normalizedTotal);
        deliveries[agentId] = new MediaDeliveryState(
            agentId,
            status,
            normalizedReceived,
            normalizedTotal,
            string.IsNullOrWhiteSpace(error) ? null : error[..Math.Min(error.Length, 500)],
            DateTimeOffset.UtcNow);
        return true;
    }

    public bool TryGetDeliveries(
        Guid mediaId,
        Guid lessonId,
        out LessonMediaEntry? entry,
        out IReadOnlyCollection<MediaDeliveryState> deliveries)
    {
        entry = null;
        deliveries = [];
        if (!_entries.TryGetValue(mediaId, out var candidate) ||
            candidate.LessonId != lessonId ||
            !_deliveries.TryGetValue(mediaId, out var current))
        {
            return false;
        }

        entry = candidate;
        deliveries = current.Values.OrderBy(item => item.AgentId).ToArray();
        return true;
    }

    public void CancelForTargets(Guid lessonId, IReadOnlyCollection<Guid> targetAgentIds)
    {
        var targets = targetAgentIds.ToHashSet();
        foreach (var entry in _entries.Values.Where(item => item.LessonId == lessonId))
        {
            if (!_deliveries.TryGetValue(entry.MediaId, out var deliveries))
            {
                continue;
            }

            foreach (var agentId in entry.TargetAgentIds.Where(targets.Contains))
            {
                if (deliveries.TryGetValue(agentId, out var current))
                {
                    deliveries[agentId] = current with
                    {
                        Status = "cancelled",
                        UpdatedAtUtc = DateTimeOffset.UtcNow
                    };
                }
            }
        }
    }

    public void RemoveLesson(Guid lessonId)
    {
        foreach (var item in _entries.Where(item => item.Value.LessonId == lessonId).ToArray())
        {
            if (_entries.TryRemove(item.Key, out var removed))
            {
                _deliveries.TryRemove(item.Key, out _);
                try { File.Delete(removed.Path); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            }
        }
    }
}

public sealed record LessonMediaEntry(
    Guid MediaId,
    Guid LessonId,
    string FileName,
    string ContentType,
    string Path,
    string Sha256,
    IReadOnlyCollection<Guid> TargetAgentIds,
    DateTimeOffset CreatedAtUtc);

public sealed record MediaDeliveryState(
    Guid AgentId,
    string Status,
    long BytesReceived,
    long TotalBytes,
    string? Error,
    DateTimeOffset UpdatedAtUtc);
