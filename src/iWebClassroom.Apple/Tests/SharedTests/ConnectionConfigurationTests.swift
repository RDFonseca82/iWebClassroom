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
