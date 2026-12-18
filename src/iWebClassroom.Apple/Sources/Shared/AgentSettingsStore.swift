import Foundation
import Security

protocol AgentTokenStoring: Sendable {
    func loadToken() -> String?
    func saveToken(_ token: String)
    func deleteToken()
}

final class KeychainAgentTokenStore: AgentTokenStoring, @unchecked Sendable {
    private let service = "app.iwebclassroom.agent.credentials"
    private let account: String

    init(account: String = "agent-token") {
        self.account = account
    }

    func loadToken() -> String? {
        let query = baseQuery
        if let token = readToken(using: query) {
            return token
        }

        // Builds produced before the runtime KeychainAccessGroup was resolved stored credentials
        // in the main application's default access group. On the first launch of an updated build,
        // copy that legacy item into the explicit shared group so the ReplayKit extension can read
        // it without forcing the school to register and approve the same iPad again.
        guard query[kSecAttrAccessGroup as String] != nil else { return nil }
        var legacyQuery = query
        legacyQuery.removeValue(forKey: kSecAttrAccessGroup as String)
        guard let legacyToken = readToken(using: legacyQuery) else { return nil }
        saveToken(legacyToken)
        if readToken(using: query) == legacyToken {
            SecItemDelete(legacyQuery as CFDictionary)
        }
        return legacyToken
    }

    private func readToken(using base: [String: Any]) -> String? {
        var query = base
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
        let query = baseQuery
        SecItemDelete(query as CFDictionary)
        if query[kSecAttrAccessGroup as String] != nil {
            var legacyQuery = query
            legacyQuery.removeValue(forKey: kSecAttrAccessGroup as String)
            SecItemDelete(legacyQuery as CFDictionary)
        }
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
    private let broadcastTokenStore: AgentTokenStoring
    private let settingsKey = "agent.settings.v1"
    private let broadcastSettingsKey = "agent.broadcast-settings.v1"
    private let broadcastRevisionKey = "broadcast.session-revision"
    private let rootCertificateKey = "agent.root-certificate.v1"
    private let broadcastActiveKey = "broadcast.active"
    private let broadcastHeartbeatKey = "broadcast.heartbeat"
    private let pendingBlackoutKey = "broadcast.pending-blackout"
    private let receivedFrameKey = "broadcast.received-screen-frame"

    init(
        defaults: UserDefaults? = nil,
        tokenStore: AgentTokenStoring = KeychainAgentTokenStore(),
        broadcastTokenStore: AgentTokenStoring = KeychainAgentTokenStore(account: "broadcast-agent-token")
    ) {
        self.defaults = defaults ?? UserDefaults(suiteName: Self.appGroup) ?? .standard
        self.tokenStore = tokenStore
        self.broadcastTokenStore = broadcastTokenStore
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

    func prepareBroadcast(
        viewers: [UUID],
        publishesStudentScreen: Bool,
        settings: AgentSettings? = nil
    ) {
        if let settings { updateBroadcastSession(settings) }
        defaults.set(viewers.map(\.uuidString), forKey: "broadcast.viewerAgentIds")
        defaults.set(publishesStudentScreen, forKey: "broadcast.studentScreen")
        defaults.synchronize()
    }

    func broadcastConfiguration() -> (AgentSettings, [UUID], Bool)? {
        let settings = broadcastSessionSettings() ?? load()
        guard settings.agentId != nil, !settings.agentToken.isEmpty else { return nil }
        let viewers = defaults.stringArray(forKey: "broadcast.viewerAgentIds")?
            .compactMap(UUID.init(uuidString:)) ?? []
        return (settings, viewers, defaults.bool(forKey: "broadcast.studentScreen"))
    }

    func broadcastConfigurationFailureMessage() -> String {
        guard let data = defaults.data(forKey: broadcastSettingsKey),
              let settings = try? JSONDecoder().decode(AgentSettings.self, from: data) else {
            return "A configuração do modo aula não chegou à extensão. Regresse à aplicação e toque novamente em Preparar modo aula."
        }
        guard settings.agentId != nil else {
            return "O dispositivo ainda não tem uma identidade de agente válida para o modo aula."
        }
        guard let token = broadcastTokenStore.loadToken(), !token.isEmpty else {
            return "A credencial protegida do modo aula não está disponível na extensão. Atualize a aplicação e prepare novamente o modo aula."
        }
        guard URL(string: settings.serverURL) != nil else {
            return "O endereço do servidor do modo aula deixou de ser válido."
        }
        return "A extensão não conseguiu preparar a ligação ao servidor."
    }

    func updateBroadcastSession(_ settings: AgentSettings) {
        guard settings.agentId != nil, !settings.agentToken.isEmpty else { return }
        guard broadcastSessionSettings() != settings else { return }
        var publicSettings = settings
        publicSettings.agentToken = ""
        guard let data = try? JSONEncoder().encode(publicSettings) else { return }
        broadcastTokenStore.saveToken(settings.agentToken)
        defaults.set(data, forKey: broadcastSettingsKey)
        defaults.set(defaults.integer(forKey: broadcastRevisionKey) + 1, forKey: broadcastRevisionKey)
        defaults.synchronize()
    }

    func broadcastSessionSettings() -> AgentSettings? {
        guard let data = defaults.data(forKey: broadcastSettingsKey),
              var settings = try? JSONDecoder().decode(AgentSettings.self, from: data),
              let token = broadcastTokenStore.loadToken(), !token.isEmpty else { return nil }
        settings.agentToken = token
        return settings
    }

    func broadcastSessionRevision() -> Int {
        defaults.integer(forKey: broadcastRevisionKey)
    }

    func clearBroadcastSession() {
        broadcastTokenStore.deleteToken()
        defaults.removeObject(forKey: broadcastSettingsKey)
        defaults.set(defaults.integer(forKey: broadcastRevisionKey) + 1, forKey: broadcastRevisionKey)
        defaults.synchronize()
    }

    func setPendingBlackout(_ enabled: Bool) {
        defaults.set(enabled, forKey: pendingBlackoutKey)
        if enabled { defaults.removeObject(forKey: receivedFrameKey) }
        defaults.synchronize()
    }

    func pendingBlackout() -> Bool? {
        guard defaults.object(forKey: pendingBlackoutKey) != nil else { return nil }
        return defaults.bool(forKey: pendingBlackoutKey)
    }

    func saveReceivedScreenFrame(_ data: Data?) {
        if let data {
            defaults.set(data, forKey: receivedFrameKey)
            defaults.set(false, forKey: pendingBlackoutKey)
        } else {
            defaults.removeObject(forKey: receivedFrameKey)
        }
        defaults.synchronize()
    }

    func receivedScreenFrame() -> Data? {
        defaults.data(forKey: receivedFrameKey)
    }

    func clearBackgroundPresentation() {
        defaults.removeObject(forKey: pendingBlackoutKey)
        defaults.removeObject(forKey: receivedFrameKey)
        defaults.synchronize()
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
        broadcastTokenStore.deleteToken()
        defaults.removeObject(forKey: settingsKey)
        defaults.removeObject(forKey: broadcastSettingsKey)
        defaults.removeObject(forKey: broadcastRevisionKey)
        defaults.removeObject(forKey: rootCertificateKey)
        defaults.removeObject(forKey: "broadcast.viewerAgentIds")
        defaults.removeObject(forKey: "broadcast.studentScreen")
        defaults.removeObject(forKey: broadcastActiveKey)
        defaults.removeObject(forKey: broadcastHeartbeatKey)
        defaults.removeObject(forKey: pendingBlackoutKey)
        defaults.removeObject(forKey: receivedFrameKey)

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
