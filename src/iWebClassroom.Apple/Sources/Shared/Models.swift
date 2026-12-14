import Foundation

enum AgentRole: Int, Codable, Sendable {
    case student = 0
    case teacher = 1
}

enum AgentPlatform: String, Codable, Sendable {
    case macOS = "macos"
    case iPadOS = "ipados"
}

enum ServerConnectionMode: String, Codable, CaseIterable, Sendable {
    case local
    case cloud

    var title: String {
        switch self {
        case .local: return "Servidor local"
        case .cloud: return "iWebIT Cloud"
        }
    }
}

enum AgentCapability: String, Codable, CaseIterable, Sendable {
    case showMessage = "show_message"
    case launchApplication = "launch_application"
    case screenShare = "screen_share"
    case receiveScreen = "receive_screen"
    case studentView = "student_view"
    case blackout
    case showMedia = "show_media"
    case selfUpdate = "self_update"
    case teacherConsole = "teacher_console"
    case sharedRooms = "shared_rooms"
}

struct EnrollmentRequest: Codable, Sendable {
    let machineId: String
    let displayName: String
    let role: AgentRole
    let classroomId: String
    let enrollmentCode: String
    let isShared: Bool
    let clientPlatform: String
    let schoolIdentifier: String?
}

struct EnrollmentResponse: Codable, Sendable {
    let agentId: UUID
    let agentToken: String
    let serverVersion: String
}

struct DisplayDescriptor: Codable, Hashable, Sendable {
    let index: Int
    let name: String
    let width: Int
    let height: Int
    let isPrimary: Bool
}

struct AgentCapabilitiesRequest: Codable, Sendable {
    let displays: [DisplayDescriptor]
    let displayName: String
    let clientVersion: String
    let clientPlatform: String
    let capabilities: [String]
}

struct AgentSummary: Codable, Sendable {
    let agentId: UUID
    let machineId: String
    let displayName: String
    let role: AgentRole
    let classroomId: String
    let isShared: Bool
    let isOnline: Bool
    let lastSeenUtc: String
    let isRoaming: Bool
    let isAssigned: Bool
    let sharedZone: String?
    let displays: [DisplayDescriptor]?
    let clientVersion: String?
    let clientPlatform: String
    let capabilities: [String]?
}

struct ResolveRoomRequest: Codable, Sendable {
    let code: String
    let studentName: String
}

struct RoamingJoinRequest: Codable, Sendable {
    let handoffToken: String
    let clientPlatform: String
}

struct ResolveRoomResponse: Codable, Sendable {
    let isLocal: Bool
    let roomName: String
    let serverUrls: [String]
    let handoffToken: String?
    let lesson: LessonSessionSummary?
}

struct RoamingJoinResponse: Codable, Sendable {
    let serverUrl: String
    let enrollment: EnrollmentResponse
    let lesson: LessonSessionSummary
}

struct LessonParticipantSummary: Codable, Sendable {
    let agentId: UUID
    let studentName: String
}

struct LessonSessionSummary: Codable, Sendable {
    let lessonId: UUID
    let roomId: String
    let teacherAgentId: UUID
    let teacherId: String
    let teacherDisplayName: String
    let roomName: String
    let isTemporary: Bool
    let joinCode: String?
    let isCloudRouted: Bool
    let startedAtUtc: String
    let expiresAtUtc: String
    let memberAgentIds: [UUID]
    let participants: [LessonParticipantSummary]
    let teacherEmail: String?
    let activePresentation: String?
    let schoolId: UUID?
}

struct LessonDocumentSummary: Codable, Identifiable, Sendable {
    let documentId: UUID
    let fileName: String
    let fileSize: Int64
    let uploadedAtUtc: String
    let isSubmission: Bool
    let submittedByAgentId: UUID?
    let submittedByName: String?

    var id: UUID { documentId }
}

enum ClassroomCommandKind: Int, Codable, Sendable {
    case showMessage = 0
    case launchApplication = 1
    case startScreenShare = 2
    case stopScreenShare = 3
    case checkForUpdate = 4
    case startBlackout = 5
    case stopBlackout = 6
    case startStudentView = 7
    case stopStudentView = 8
    case showMedia = 9
    case stopMedia = 10
}

struct ClassroomCommand: Codable, Sendable {
    let commandId: UUID
    let kind: ClassroomCommandKind
    let payload: JSONValue
    let issuedAtUtc: String
}

enum JSONValue: Codable, Sendable, Equatable {
    case string(String)
    case number(Double)
    case bool(Bool)
    case object([String: JSONValue])
    case array([JSONValue])
    case null

    init(from decoder: Decoder) throws {
        let container = try decoder.singleValueContainer()
        if container.decodeNil() { self = .null }
        else if let value = try? container.decode(Bool.self) { self = .bool(value) }
        else if let value = try? container.decode(Double.self) { self = .number(value) }
        else if let value = try? container.decode(String.self) { self = .string(value) }
        else if let value = try? container.decode([String: JSONValue].self) { self = .object(value) }
        else { self = .array(try container.decode([JSONValue].self)) }
    }

    func encode(to encoder: Encoder) throws {
        var container = encoder.singleValueContainer()
        switch self {
        case .string(let value): try container.encode(value)
        case .number(let value): try container.encode(value)
        case .bool(let value): try container.encode(value)
        case .object(let value): try container.encode(value)
        case .array(let value): try container.encode(value)
        case .null: try container.encodeNil()
        }
    }

    subscript(_ key: String) -> JSONValue? {
        guard case .object(let values) = self else { return nil }
        return values[key]
    }

    var stringValue: String? {
        guard case .string(let value) = self else { return nil }
        return value
    }

    var intValue: Int? {
        guard case .number(let value) = self else { return nil }
        return Int(value)
    }

    var uuidArray: [UUID] {
        guard case .array(let values) = self else { return [] }
        return values.compactMap { value in
            guard case .string(let raw) = value else { return nil }
            return UUID(uuidString: raw)
        }
    }
}

struct AgentSettings: Codable, Equatable, Sendable {
    var serverURL: String
    var connectionMode: ServerConnectionMode
    var schoolIdentifier: String
    var agentId: UUID?
    var agentToken: String
    var displayName: String
    var role: AgentRole
    var classroomId: String
    var isShared: Bool
    var machineId: String

    static var initial: AgentSettings {
        #if os(macOS)
        let defaultDisplayName = Host.current().localizedName ?? ProcessInfo.processInfo.hostName
        #else
        let defaultDisplayName = "iPad"
        #endif
        return AgentSettings(
            serverURL: "https://localhost:7443",
            connectionMode: .local,
            schoolIdentifier: "",
            agentId: nil,
            agentToken: "",
            displayName: defaultDisplayName,
            role: .student,
            classroomId: "PENDENTE",
            isShared: false,
            machineId: UUID().uuidString.lowercased()
        )
    }

    var isRegistered: Bool {
        agentId != nil && !agentToken.isEmpty
    }

    private enum CodingKeys: String, CodingKey {
        case serverURL, connectionMode, schoolIdentifier, agentId, agentToken, displayName
        case role, classroomId, isShared, machineId
    }

    init(
        serverURL: String,
        connectionMode: ServerConnectionMode,
        schoolIdentifier: String,
        agentId: UUID?,
        agentToken: String,
        displayName: String,
        role: AgentRole,
        classroomId: String,
        isShared: Bool,
        machineId: String
    ) {
        self.serverURL = serverURL
        self.connectionMode = connectionMode
        self.schoolIdentifier = schoolIdentifier
        self.agentId = agentId
        self.agentToken = agentToken
        self.displayName = displayName
        self.role = role
        self.classroomId = classroomId
        self.isShared = isShared
        self.machineId = machineId
    }

    init(from decoder: Decoder) throws {
        let container = try decoder.container(keyedBy: CodingKeys.self)
        serverURL = try container.decode(String.self, forKey: .serverURL)
        connectionMode = try container.decodeIfPresent(ServerConnectionMode.self, forKey: .connectionMode) ?? .local
        schoolIdentifier = try container.decodeIfPresent(String.self, forKey: .schoolIdentifier) ?? ""
        agentId = try container.decodeIfPresent(UUID.self, forKey: .agentId)
        agentToken = try container.decodeIfPresent(String.self, forKey: .agentToken) ?? ""
        displayName = try container.decode(String.self, forKey: .displayName)
        role = try container.decode(AgentRole.self, forKey: .role)
        classroomId = try container.decode(String.self, forKey: .classroomId)
        isShared = try container.decode(Bool.self, forKey: .isShared)
        machineId = try container.decode(String.self, forKey: .machineId)
    }
}

struct MediaDeliveryReport: Codable, Sendable {
    let status: String
    let bytesReceived: Int64
    let totalBytes: Int64
    let error: String?
}

struct MediaPresentation: Identifiable, Sendable {
    let id: UUID
    let lessonId: UUID
    let fileURL: URL
    let contentType: String
}

struct AgentAlert: Identifiable, Sendable {
    let id = UUID()
    let title: String
    let message: String
}

struct AgentLogEntry: Codable, Identifiable, Sendable {
    let id: UUID
    let occurredAtUTC: Date
    let level: String
    let componentVersion: String?
    let category: String
    let eventCode: String?
    let message: String
    let exception: String?

    enum CodingKeys: String, CodingKey {
        case id = "event_id"
        case occurredAtUTC = "occurred_at_utc"
        case level
        case componentVersion = "component_version"
        case category
        case eventCode = "event_code"
        case message
        case exception
    }
}

struct AgentLogUploadRequest: Codable, Sendable {
    let entries: [AgentLogEntry]
}

struct AgentLogAcceptedResponse: Codable, Sendable {
    let accepted: Int
}

struct AgentUsageSnapshot: Codable, Sendable {
    let date: String
    let processStarts: Int
    let connectedSeconds: Int64
}
