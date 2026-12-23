using System.Text.Json;

namespace IWebClassroom.Contracts;

public sealed record EnrollmentRequest(
    string MachineId,
    string DisplayName,
    AgentRole Role,
    string ClassroomId,
    string EnrollmentCode,
    bool IsShared = false,
    string ClientPlatform = DevicePlatforms.Windows,
    string? SchoolIdentifier = null,
    Guid? SchoolId = null);

public sealed record EnrollmentResponse(
    Guid AgentId,
    string AgentToken,
    string ServerVersion);

public sealed record AgentSummary(
    Guid AgentId,
    string MachineId,
    string DisplayName,
    AgentRole Role,
    string ClassroomId,
    bool IsShared,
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
    bool IsApproved = true,
    bool MachineOnline = false);

public sealed record DisplayDescriptor(
    int Index,
    string Name,
    int Width,
    int Height,
    bool IsPrimary);

public sealed record AgentCapabilitiesRequest(
    IReadOnlyCollection<DisplayDescriptor> Displays,
    string? DisplayName = null,
    string? ClientVersion = null,
    string? ClientPlatform = null,
    IReadOnlyCollection<string>? Capabilities = null);

public sealed record TeacherAccessRequest(string Email);

public sealed record TeacherAccessVerifyRequest(string Email, string Code);

public sealed record TeacherAccessChallengeResponse(DateTimeOffset ExpiresAtUtc);

public sealed record TeacherSessionResponse(
    string SessionToken,
    string TeacherId,
    string TeacherName,
    DateTimeOffset ExpiresAtUtc);

public sealed record TeacherIdentity(
    string TeacherId,
    string DisplayName,
    string? Email = null,
    Guid? SchoolId = null,
    string? SchoolIdentifier = null);

public sealed record ClassroomDefinition(
    string ClassroomId,
    string Code,
    string Name);

public sealed record AvailableRoomSummary(
    Guid LessonId,
    string RoomId,
    string RoomName,
    string TeacherDisplayName,
    DateTimeOffset ExpiresAtUtc);

public sealed record JoinRoomRequest(Guid LessonId, string Pin, string StudentName);

public sealed record ResolveRoomRequest(string Code, string StudentName);

public sealed record ResolveRoomResponse(
    bool IsLocal,
    string RoomName,
    IReadOnlyCollection<string> ServerUrls,
    string? HandoffToken,
    LessonSessionSummary? Lesson);

public sealed record RoamingJoinRequest(
    string HandoffToken,
    string ClientPlatform = DevicePlatforms.Windows);

public sealed record RoamingJoinResponse(
    string ServerUrl,
    EnrollmentResponse Enrollment,
    LessonSessionSummary Lesson);

public sealed record LessonParticipantSummary(Guid AgentId, string StudentName);

public sealed record ClassroomCommand(
    Guid CommandId,
    ClassroomCommandKind Kind,
    JsonElement Payload,
    DateTimeOffset IssuedAtUtc);

public sealed record CommandRequest(
    IReadOnlyCollection<Guid> TargetAgentIds,
    ClassroomCommandKind Kind,
    JsonElement Payload);

public sealed record MediaDeliveryReport(
    string Status,
    long BytesReceived,
    long TotalBytes,
    string? Error = null);

public sealed record LessonDocumentSummary(
    Guid DocumentId,
    string FileName,
    long FileSize,
    DateTimeOffset UploadedAtUtc,
    bool IsSubmission = false,
    Guid? SubmittedByAgentId = null,
    string? SubmittedByName = null);

public sealed record ExtendLessonRequest(int Minutes);

public sealed record ClassroomApplication(
    string Id,
    string DisplayName,
    string FileName,
    string? Arguments = null);

public sealed record StartLessonRequest(
    string RoomId,
    Guid TeacherAgentId,
    int DurationMinutes = 180,
    bool IsTemporary = false,
    string? RoomName = null);

public sealed record LessonSessionSummary(
    Guid LessonId,
    string RoomId,
    Guid TeacherAgentId,
    string TeacherId,
    string TeacherDisplayName,
    string RoomName,
    bool IsTemporary,
    string? JoinCode,
    bool IsCloudRouted,
    DateTimeOffset StartedAtUtc,
    DateTimeOffset ExpiresAtUtc,
    IReadOnlyCollection<Guid> MemberAgentIds,
    IReadOnlyCollection<LessonParticipantSummary> Participants,
    string? TeacherEmail = null,
    string? ActivePresentation = null,
    Guid? SchoolId = null);

public sealed record TeacherOverview(
    IReadOnlyCollection<AgentSummary> Agents,
    IReadOnlyCollection<LessonSessionSummary> Lessons,
    IReadOnlyCollection<ClassroomDefinition> FixedRooms,
    TeacherIdentity Teacher,
    int DefaultLessonDurationMinutes,
    IReadOnlyCollection<ClassroomApplication>? Applications = null);

public sealed record UpdateManifest(
    string Component,
    string Channel,
    string Version,
    Uri DownloadUrl,
    string Sha256,
    string SignerThumbprint,
    bool Mandatory,
    DateTimeOffset PublishedAtUtc,
    string? ReleaseSummary = null);
