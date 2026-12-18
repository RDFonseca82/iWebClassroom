import Foundation
import XCTest
@testable import iWebClassroomAgent

final class ConnectionConfigurationTests: XCTestCase {
    func testNIFIsNormalizedAndValidatedLikeCloudContract() throws {
        XCTAssertEqual(
            try ConnectionConfiguration.validatedSchoolIdentifier(" 500 123-456 "),
            "500123456"
        )
        XCTAssertThrowsError(try ConnectionConfiguration.validatedSchoolIdentifier(" 12 "))
    }

    func testLocalURLKeepsCurrentCertificateBootstrapPorts() throws {
        let configured = try ConnectionConfiguration.serverURL(from: "classroom.local", mode: .local)
        let secure = try LocalServerTrustBootstrapper.secureURL(from: configured)
        XCTAssertEqual(secure.absoluteString, "https://classroom.local:7443")
    }

    func testCloudRequiresPublicHTTPSAndUsesPort443() throws {
        XCTAssertEqual(
            try ConnectionConfiguration.serverURL(
                from: "https://classroom-srv01.iwebclassroom.app:443/",
                mode: .cloud
            ).absoluteString,
            "https://classroom-srv01.iwebclassroom.app"
        )
        XCTAssertThrowsError(
            try ConnectionConfiguration.serverURL(from: "http://cloud.example.test", mode: .cloud)
        )
        XCTAssertThrowsError(
            try ConnectionConfiguration.serverURL(from: "https://192.168.1.20", mode: .cloud)
        )
    }

    func testEnrollmentPayloadsUseExistingServerContract() throws {
        let local = EnrollmentRequest(
            machineId: "machine", displayName: "iPad", role: .student,
            classroomId: "PENDENTE", enrollmentCode: "code", isShared: false,
            clientPlatform: AgentPlatform.iPadOS.rawValue, schoolIdentifier: nil
        )
        let cloud = EnrollmentRequest(
            machineId: "machine", displayName: "Mac", role: .student,
            classroomId: "PENDENTE", enrollmentCode: "", isShared: false,
            clientPlatform: AgentPlatform.macOS.rawValue, schoolIdentifier: "500123456"
        )
        let localObject = try jsonObject(local)
        let cloudObject = try jsonObject(cloud)
        XCTAssertEqual(localObject["clientPlatform"] as? String, "ipados")
        XCTAssertNil(localObject["schoolIdentifier"])
        XCTAssertEqual(cloudObject["clientPlatform"] as? String, "macos")
        XCTAssertEqual(cloudObject["schoolIdentifier"] as? String, "500123456")
    }

    func testSettingsPersistModeButProtectTokenInKeychainStore() throws {
        let suite = "iWebClassroom-tests-\(UUID().uuidString)"
        let defaults = try XCTUnwrap(UserDefaults(suiteName: suite))
        defer { defaults.removePersistentDomain(forName: suite) }
        let tokens = MemoryTokenStore()
        let store = AgentSettingsStore(defaults: defaults, tokenStore: tokens)
        var settings = AgentSettings.initial
        settings.serverURL = "https://cloud.example.test"
        settings.connectionMode = .cloud
        settings.schoolIdentifier = "500123456"
        settings.agentId = UUID()
        settings.agentToken = "protected-agent-token"
        store.save(settings)

        let encoded = try XCTUnwrap(defaults.data(forKey: "agent.settings.v1"))
        XCTAssertFalse(String(decoding: encoded, as: UTF8.self).contains("protected-agent-token"))
        XCTAssertEqual(tokens.token, "protected-agent-token")
        XCTAssertEqual(store.load(), settings)
    }

    func testStoredCredentialsAuthorizeProfileCapabilitiesAndSignalR() throws {
        var settings = AgentSettings.initial
        settings.agentId = UUID()
        settings.agentToken = "protected-agent-token"
        let client = AgentAPIClient(
            baseURL: try XCTUnwrap(URL(string: "https://cloud.example.test")),
            session: .shared,
            settings: settings
        )
        let request = try client.authenticatedRequest(path: "/api/v1/agent/profile")
        XCTAssertEqual(request.value(forHTTPHeaderField: "X-Agent-Id"), settings.agentId?.uuidString)
        XCTAssertEqual(request.value(forHTTPHeaderField: "X-Agent-Token"), "protected-agent-token")

        let hub = ClassroomHubConnection.authenticationHeaders(settings: settings)
        XCTAssertEqual(hub["X-Agent-Id"], settings.agentId?.uuidString)
        XCTAssertEqual(hub["X-Agent-Token"], "protected-agent-token")
    }

    func testReplayKitUsesTemporarySharedRoomCredentialsAndTracksSessionChanges() throws {
        let suite = "iWebClassroom-tests-\(UUID().uuidString)"
        let defaults = try XCTUnwrap(UserDefaults(suiteName: suite))
        defer { defaults.removePersistentDomain(forName: suite) }
        let baseTokens = MemoryTokenStore()
        let broadcastTokens = MemoryTokenStore()
        let store = AgentSettingsStore(
            defaults: defaults,
            tokenStore: baseTokens,
            broadcastTokenStore: broadcastTokens
        )
        var base = AgentSettings.initial
        base.serverURL = "https://school.example.test"
        base.connectionMode = .cloud
        base.schoolIdentifier = "500123456"
        base.agentId = UUID()
        base.agentToken = "base-token"
        store.save(base)

        var roaming = base
        roaming.serverURL = "https://lesson-host.example.test"
        roaming.agentId = UUID()
        roaming.agentToken = "temporary-room-token"
        roaming.classroomId = "PARTILHADO"
        roaming.isShared = true
        store.prepareBroadcast(
            viewers: [UUID()],
            publishesStudentScreen: true,
            settings: roaming
        )

        let firstRevision = store.broadcastSessionRevision()
        let configuration = try XCTUnwrap(store.broadcastConfiguration())
        XCTAssertGreaterThan(firstRevision, 0)
        XCTAssertEqual(configuration.0.serverURL, roaming.serverURL)
        XCTAssertEqual(configuration.0.agentId, roaming.agentId)
        XCTAssertEqual(configuration.0.agentToken, "temporary-room-token")
        XCTAssertEqual(configuration.2, true)
        XCTAssertEqual(baseTokens.token, "base-token")
        XCTAssertEqual(broadcastTokens.token, "temporary-room-token")

        store.updateBroadcastSession(roaming)
        XCTAssertEqual(store.broadcastSessionRevision(), firstRevision)
    }

    func testReplayKitPersistsBackgroundPresentationUntilMainAppReturns() throws {
        let suite = "iWebClassroom-tests-\(UUID().uuidString)"
        let defaults = try XCTUnwrap(UserDefaults(suiteName: suite))
        defer { defaults.removePersistentDomain(forName: suite) }
        let store = AgentSettingsStore(
            defaults: defaults,
            tokenStore: MemoryTokenStore(),
            broadcastTokenStore: MemoryTokenStore()
        )
        let frame = Data([1, 2, 3, 4])
        store.setPendingBlackout(true)
        XCTAssertEqual(store.pendingBlackout(), true)
        store.saveReceivedScreenFrame(frame)
        XCTAssertEqual(store.pendingBlackout(), false)
        XCTAssertEqual(store.receivedScreenFrame(), frame)
        store.clearBackgroundPresentation()
        XCTAssertNil(store.pendingBlackout())
        XCTAssertNil(store.receivedScreenFrame())
    }

    func testReplayKitExplainsMissingSharedKeychainCredential() throws {
        let suite = "iWebClassroom-tests-\(UUID().uuidString)"
        let defaults = try XCTUnwrap(UserDefaults(suiteName: suite))
        defer { defaults.removePersistentDomain(forName: suite) }
        let broadcastTokens = MemoryTokenStore()
        let store = AgentSettingsStore(
            defaults: defaults,
            tokenStore: MemoryTokenStore(),
            broadcastTokenStore: broadcastTokens
        )
        var settings = AgentSettings.initial
        settings.serverURL = "https://cloud.example.test"
        settings.agentId = UUID()
        settings.agentToken = "shared-token"
        store.prepareBroadcast(viewers: [], publishesStudentScreen: false, settings: settings)

        broadcastTokens.deleteToken()

        XCTAssertNil(store.broadcastConfiguration())
        XCTAssertTrue(store.broadcastConfigurationFailureMessage().contains("credencial protegida"))
    }

    func testLessonSummaryDecodesExistingServerContract() throws {
        let lessonId = UUID()
        let teacherAgentId = UUID()
        let studentAgentId = UUID()
        let schoolId = UUID()
        let json = """
        {
          "lessonId": "\(lessonId.uuidString)",
          "roomId": "7A",
          "teacherAgentId": "\(teacherAgentId.uuidString)",
          "teacherId": "teacher-1",
          "teacherDisplayName": "Ana Professora",
          "roomName": "Matemática · 7.º A",
          "isTemporary": false,
          "joinCode": null,
          "isCloudRouted": true,
          "startedAtUtc": "2026-12-14T08:00:00Z",
          "expiresAtUtc": "2026-12-14T09:30:00Z",
          "memberAgentIds": ["\(studentAgentId.uuidString)"],
          "participants": [{"agentId":"\(studentAgentId.uuidString)","studentName":"Joana"}],
          "teacherEmail": "ana@example.test",
          "activePresentation": null,
          "schoolId": "\(schoolId.uuidString)"
        }
        """
        let lesson = try JSONDecoder().decode(LessonSessionSummary.self, from: Data(json.utf8))
        XCTAssertEqual(lesson.lessonId, lessonId)
        XCTAssertEqual(lesson.roomName, "Matemática · 7.º A")
        XCTAssertEqual(lesson.teacherDisplayName, "Ana Professora")
        XCTAssertEqual(lesson.teacherEmail, "ana@example.test")
        XCTAssertEqual(lesson.participants.first?.studentName, "Joana")
        XCTAssertEqual(lesson.schoolId, schoolId)
    }

    func testSignalRHeartbeatAndLessonEndedUseExistingHubProtocol() {
        XCTAssertEqual(ClassroomHubConnection.pingFrame, "{\"type\":6}\u{001e}")
        let lessonId = UUID()
        XCTAssertEqual(
            ClassroomHubConnection.lessonEndedIdentifier(
                target: "LessonEnded",
                arguments: [lessonId.uuidString]
            ),
            lessonId
        )
        XCTAssertNil(
            ClassroomHubConnection.lessonEndedIdentifier(
                target: "OtherEvent",
                arguments: [lessonId.uuidString]
            )
        )
        XCTAssertEqual(
            ClassroomHubConnection.documentsChangedIdentifier(
                target: "DocumentsChanged",
                arguments: [lessonId.uuidString]
            ),
            lessonId
        )
    }

    func testLessonDocumentDecodesExistingServerContract() throws {
        let documentId = UUID()
        let json = """
        {
          "documentId": "\(documentId.uuidString)",
          "fileName": "Ficha 1.pdf",
          "fileSize": 4096,
          "uploadedAtUtc": "2026-12-14T09:00:00Z",
          "isSubmission": false,
          "submittedByAgentId": null,
          "submittedByName": null
        }
        """
        let document = try JSONDecoder().decode(LessonDocumentSummary.self, from: Data(json.utf8))
        XCTAssertEqual(document.id, documentId)
        XCTAssertEqual(document.fileName, "Ficha 1.pdf")
        XCTAssertEqual(document.fileSize, 4096)
        XCTAssertFalse(document.isSubmission)
    }

    func testUnregisterClearsCredentialsAndConnectionConfiguration() throws {
        let suite = "iWebClassroom-tests-\(UUID().uuidString)"
        let defaults = try XCTUnwrap(UserDefaults(suiteName: suite))
        defer { defaults.removePersistentDomain(forName: suite) }
        let tokens = MemoryTokenStore()
        let broadcastTokens = MemoryTokenStore()
        let store = AgentSettingsStore(
            defaults: defaults,
            tokenStore: tokens,
            broadcastTokenStore: broadcastTokens
        )
        var settings = AgentSettings.initial
        settings.serverURL = "https://cloud.example.test"
        settings.connectionMode = .cloud
        settings.schoolIdentifier = "500123456"
        settings.agentId = UUID()
        settings.agentToken = "protected-agent-token"
        settings.machineId = "stable-machine-id"
        settings.displayName = "Mac da biblioteca"
        store.save(settings)
        store.saveRootCertificate(Data([1, 2, 3]), for: "cloud.example.test")
        store.prepareBroadcast(viewers: [UUID()], publishesStudentScreen: true)
        store.markBroadcastActive(true, now: Date(timeIntervalSince1970: 100))

        let reset = store.clearRegistration(preserving: settings)

        XCTAssertNil(reset.agentId)
        XCTAssertTrue(reset.agentToken.isEmpty)
        XCTAssertFalse(reset.isRegistered)
        XCTAssertEqual(reset.machineId, "stable-machine-id")
        XCTAssertEqual(reset.displayName, "Mac da biblioteca")
        XCTAssertEqual(reset.connectionMode, .local)
        XCTAssertTrue(reset.schoolIdentifier.isEmpty)
        XCTAssertNil(tokens.token)
        XCTAssertNil(broadcastTokens.token)
        XCTAssertNil(store.rootCertificate(for: "cloud.example.test"))
        XCTAssertFalse(store.isBroadcastLikelyActive(now: Date(timeIntervalSince1970: 101)))
    }

    func testReplayKitHeartbeatExpiresWhenExtensionStopsUpdating() throws {
        let suite = "iWebClassroom-tests-\(UUID().uuidString)"
        let defaults = try XCTUnwrap(UserDefaults(suiteName: suite))
        defer { defaults.removePersistentDomain(forName: suite) }
        let store = AgentSettingsStore(defaults: defaults, tokenStore: MemoryTokenStore())
        let start = Date(timeIntervalSince1970: 1_000)
        store.markBroadcastActive(true, now: start)
        XCTAssertTrue(store.isBroadcastLikelyActive(now: start.addingTimeInterval(10)))
        XCTAssertFalse(store.isBroadcastLikelyActive(now: start.addingTimeInterval(21)))
        store.markBroadcastActive(false, now: start)
        XCTAssertFalse(store.isBroadcastLikelyActive(now: start))
    }

    private func jsonObject<T: Encodable>(_ value: T) throws -> [String: Any] {
        try XCTUnwrap(JSONSerialization.jsonObject(with: JSONEncoder().encode(value)) as? [String: Any])
    }
}

private final class MemoryTokenStore: AgentTokenStoring, @unchecked Sendable {
    var token: String?
    func loadToken() -> String? { token }
    func saveToken(_ token: String) { self.token = token }
    func deleteToken() { token = nil }
}
