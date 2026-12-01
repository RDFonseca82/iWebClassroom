using System.Collections.Concurrent;
using System.Text.Json;
using IWebClassroom.Contracts;
using IWebClassroom.Server.Configuration;
using Microsoft.Extensions.Options;

namespace IWebClassroom.Server.Services;

public sealed class LessonDocumentStore
{
    private static readonly HashSet<string> AllowedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".pdf", ".doc", ".docx", ".xls", ".xlsx", ".ppt", ".pptx"
    };

    private readonly ConcurrentDictionary<Guid, LessonDocumentEntry> _entries = new();
    private readonly string _directory;

    public LessonDocumentStore(IOptions<ClassroomOptions> options, IWebHostEnvironment environment)
    {
        var dataDirectory = Path.IsPathRooted(options.Value.DataDirectory)
            ? options.Value.DataDirectory
            : Path.Combine(environment.ContentRootPath, options.Value.DataDirectory);
        _directory = Path.Combine(dataDirectory, "lesson-documents");
        Directory.CreateDirectory(_directory);
        foreach (var metadataPath in Directory.GetFiles(_directory, "*.json"))
        {
            try
            {
                var persisted = JsonSerializer.Deserialize<PersistedLessonDocument>(File.ReadAllText(metadataPath));
                if (persisted is null || !AllowedExtensions.Contains(persisted.Extension))
                {
                    continue;
                }
                var path = Path.Combine(_directory, persisted.DocumentId.ToString("N") + persisted.Extension);
                if (File.Exists(path))
                {
                    _entries[persisted.DocumentId] = new LessonDocumentEntry(
                        persisted.DocumentId, persisted.LessonId, persisted.FileName, persisted.ContentType,
                        path, new FileInfo(path).Length, persisted.UploadedAtUtc, persisted.IsSubmission,
                        persisted.SubmittedByAgentId, persisted.SubmittedByName);
                }
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
            {
                // A damaged sidecar is ignored; the lesson can continue without that document.
            }
        }
    }

    public async Task<LessonDocumentSummary> CreateAsync(
        Guid lessonId,
        string fileName,
        string contentType,
        Stream content,
        CancellationToken cancellationToken,
        bool isSubmission = false,
        Guid? submittedByAgentId = null,
        string? submittedByName = null)
    {
        var safeName = Path.GetFileName(fileName).Trim();
        var extension = Path.GetExtension(safeName);
        if (safeName.Length is < 1 or > 180 || !AllowedExtensions.Contains(extension))
        {
            throw new InvalidOperationException("Unsupported lesson document.");
        }

        var id = Guid.NewGuid();
        var path = Path.Combine(_directory, id.ToString("N") + extension.ToLowerInvariant());
        try
        {
            await using (var output = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.Read, 81920, true))
            {
                await content.CopyToAsync(output, cancellationToken);
            }

            var length = new FileInfo(path).Length;
            if (length is < 1 or > 100_000_000)
            {
                throw new InvalidOperationException("Lesson documents must contain between 1 byte and 100 MB.");
            }

            var entry = new LessonDocumentEntry(
                id,
                lessonId,
                safeName,
                string.IsNullOrWhiteSpace(contentType) ? "application/octet-stream" : contentType,
                path,
                length,
                DateTimeOffset.UtcNow,
                isSubmission,
                submittedByAgentId,
                string.IsNullOrWhiteSpace(submittedByName) ? null : submittedByName.Trim());
            _entries[id] = entry;
            await File.WriteAllTextAsync(
                MetadataPath(id),
                JsonSerializer.Serialize(new PersistedLessonDocument(
                    id, lessonId, safeName, entry.ContentType, extension.ToLowerInvariant(), entry.UploadedAtUtc,
                    entry.IsSubmission, entry.SubmittedByAgentId, entry.SubmittedByName)),
                cancellationToken);
            return ToSummary(entry);
        }
        catch
        {
            _entries.TryRemove(id, out _);
            try { File.Delete(path); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            try { File.Delete(MetadataPath(id)); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            throw;
        }
    }

    public IReadOnlyCollection<LessonDocumentSummary> List(Guid lessonId) =>
        _entries.Values
            .Where(item => item.LessonId == lessonId)
            .OrderBy(item => item.UploadedAtUtc)
            .Select(ToSummary)
            .ToArray();

    public IReadOnlyCollection<LessonDocumentSummary> ListMaterials(Guid lessonId) =>
        _entries.Values
            .Where(item => item.LessonId == lessonId && !item.IsSubmission)
            .OrderBy(item => item.UploadedAtUtc)
            .Select(ToSummary)
            .ToArray();

    public bool TryOpen(Guid lessonId, Guid documentId, out LessonDocumentEntry? entry)
    {
        entry = null;
        if (!_entries.TryGetValue(documentId, out var candidate) || candidate.LessonId != lessonId || !File.Exists(candidate.Path))
        {
            return false;
        }

        entry = candidate;
        return true;
    }

    public bool Remove(Guid lessonId, Guid documentId)
    {
        if (!_entries.TryGetValue(documentId, out var candidate) || candidate.LessonId != lessonId ||
            !_entries.TryRemove(documentId, out var removed))
        {
            return false;
        }

        DeleteFiles(removed);
        return true;
    }

    public void RemoveLesson(Guid lessonId)
    {
        foreach (var item in _entries.Where(item => item.Value.LessonId == lessonId).ToArray())
        {
            if (_entries.TryRemove(item.Key, out var removed))
            {
                DeleteFiles(removed);
            }
        }
    }

    private static LessonDocumentSummary ToSummary(LessonDocumentEntry entry) =>
        new(entry.DocumentId, entry.FileName, entry.FileSize, entry.UploadedAtUtc,
            entry.IsSubmission, entry.SubmittedByAgentId, entry.SubmittedByName);

    private string MetadataPath(Guid documentId) => Path.Combine(_directory, documentId.ToString("N") + ".json");

    private void DeleteFiles(LessonDocumentEntry entry)
    {
        try { File.Delete(entry.Path); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        try { File.Delete(MetadataPath(entry.DocumentId)); } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }
}

public sealed record LessonDocumentEntry(
    Guid DocumentId,
    Guid LessonId,
    string FileName,
    string ContentType,
    string Path,
    long FileSize,
    DateTimeOffset UploadedAtUtc,
    bool IsSubmission,
    Guid? SubmittedByAgentId,
    string? SubmittedByName);

public sealed record PersistedLessonDocument(
    Guid DocumentId,
    Guid LessonId,
    string FileName,
    string ContentType,
    string Extension,
    DateTimeOffset UploadedAtUtc,
    bool IsSubmission = false,
    Guid? SubmittedByAgentId = null,
    string? SubmittedByName = null);
