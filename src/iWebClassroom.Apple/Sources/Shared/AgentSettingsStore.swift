import Foundation
import Security

protocol AgentTokenStoring: Sendable {
    func loadToken() -> String?
    func saveToken(_ token: String)
    func deleteToken()
}

final class KeychainAgentTokenStore: AgentTokenStoring, @unchecked Sendable {
    private let service = "app.iwebclassroom.agent.credentials"
    private let account = "agent-token"

    func loadToken() -> String? {
        var query = baseQuery
        query[kSecReturnData as String] = true
        query[kSecMatchLimit as String] = kSecMatchLimitOne
        var value: CFTypeRef?
        guard SecItemCopyMatching(query as CFDictionary, &value) == errSecSuccess,
              let data = value as? Data else { return nil }
        return String(data: data, encoding: .utf8)
    }

    func saveToken(_ token: String) {
        guard !token.isEmpty, let data = token.data(using: .utf8) else {
            deleteToken()
            return
        }
        let query = baseQuery
        let attributes: [String: Any] = [
            kSecValueData as String: data,
            kSecAttrAccessible as String: kSecAttrAccessibleAfterFirstUnlockThisDeviceOnly
        ]
        if SecItemUpdate(query as CFDictionary, attributes as CFDictionary) == errSecItemNotFound {
            var inserted = query
            attributes.forEach { inserted[$0.key] = $0.value }
            SecItemAdd(inserted as CFDictionary, nil)
        }
    }

    func deleteToken() {
        SecItemDelete(baseQuery as CFDictionary)
    }

    private var baseQuery: [String: Any] {
        var query: [String: Any] = [
            kSecClass as String: kSecClassGenericPassword,
            kSecAttrService as String: service,
            kSecAttrAccount as String: account
        ]
        if let group = Bundle.main.object(forInfoDictionaryKey: "KeychainAccessGroup") as? String,
           !group.isEmpty, !group.contains("$(") {
            query[kSecAttrAccessGroup as String] = group
        }
        return query
    }
}

final class AgentSettingsStore: @unchecked Sendable {
    static let appGroup = "group.app.iwebclassroom.agent"
    private let defaults: UserDefaults
    private let tokenStore: AgentTokenStoring
    private let settingsKey = "agent.settings.v1"
    private let rootCertificateKey = "agent.root-certificate.v1"
    private let broadcastActiveKey = "broadcast.active"
    private let broadcastHeartbeatKey = "broadcast.heartbeat"

    init(defaults: UserDefaults? = nil, tokenStore: AgentTokenStoring = KeychainAgentTokenStore()) {
        self.defaults = defaults ?? UserDefaults(suiteName: Self.appGroup) ?? .standard
        self.tokenStore = tokenStore
    }

    func load() -> AgentSettings {
        guard let data = defaults.data(forKey: settingsKey),
              let value = try? JSONDecoder().decode(AgentSettings.self, from: data) else {
            let initial = AgentSettings.initial
            save(initial)
            return initial
        }
        var hydrated = value
        if let protectedToken = tokenStore.loadToken(), !protectedToken.isEmpty {
            hydrated.agentToken = protectedToken
        } else if !value.agentToken.isEmpty {
            tokenStore.saveToken(value.agentToken)
            var sanitized = value
            sanitized.agentToken = ""
            defaults.set(try? JSONEncoder().encode(sanitized), forKey: settingsKey)
        }
        return hydrated
    }

    func save(_ settings: AgentSettings) {
        if settings.agentToken.isEmpty { tokenStore.deleteToken() }
        else { tokenStore.saveToken(settings.agentToken) }
        var publicSettings = settings
        publicSettings.agentToken = ""
        guard let data = try? JSONEncoder().encode(publicSettings) else { return }
        defaults.set(data, forKey: settingsKey)
    }

    func saveRootCertificate(_ data: Data, for host: String) {
        var certificates = rootCertificates()
        certificates[host.lowercased()] = data
        defaults.set(try? JSONEncoder().encode(certificates), forKey: rootCertificateKey)
    }

    func rootCertificate(for host: String) -> Data? {
        rootCertificates()[host.lowercased()]
    }

    func prepareBroadcast(viewers: [UUID], publishesStudentScreen: Bool) {
        defaults.set(viewers.map(\.uuidString), forKey: "broadcast.viewerAgentIds")
        defaults.set(publishesStudentScreen, forKey: "broadcast.studentScreen")
        defaults.synchronize()
    }

    func broadcastConfiguration() -> (AgentSettings, [UUID], Bool)? {
        let settings = load()
        guard settings.agentId != nil, !settings.agentToken.isEmpty else { return nil }
        let viewers = defaults.stringArray(forKey: "broadcast.viewerAgentIds")?
            .compactMap(UUID.init(uuidString:)) ?? []
        return (settings, viewers, defaults.bool(forKey: "broadcast.studentScreen"))
    }

    func markBroadcastActive(_ active: Bool, now: Date = Date()) {
        defaults.set(active, forKey: broadcastActiveKey)
        if active {
            defaults.set(now.timeIntervalSince1970, forKey: broadcastHeartbeatKey)
        } else {
            defaults.removeObject(forKey: broadcastHeartbeatKey)
        }
        defaults.synchronize()
    }

    func isBroadcastLikelyActive(now: Date = Date()) -> Bool {
        guard defaults.bool(forKey: broadcastActiveKey) else { return false }
        let heartbeat = defaults.double(forKey: broadcastHeartbeatKey)
        return heartbeat > 0 && now.timeIntervalSince1970 - heartbeat < 20
    }

    @discardableResult
    func clearRegistration(preserving current: AgentSettings) -> AgentSettings {
        tokenStore.deleteToken()
        defaults.removeObject(forKey: settingsKey)
        defaults.removeObject(forKey: rootCertificateKey)
        defaults.removeObject(forKey: "broadcast.viewerAgentIds")
        defaults.removeObject(forKey: "broadcast.studentScreen")
        defaults.removeObject(forKey: broadcastActiveKey)
        defaults.removeObject(forKey: broadcastHeartbeatKey)

        var reset = AgentSettings.initial
        reset.machineId = current.machineId
        reset.displayName = current.displayName
        save(reset)
        defaults.synchronize()
        return reset
    }

    private func rootCertificates() -> [String: Data] {
        guard let data = defaults.data(forKey: rootCertificateKey),
              let values = try? JSONDecoder().decode([String: Data].self, from: data) else {
            return [:]
        }
        return values
    }
}
