import Foundation

final class AgentSettingsStore: @unchecked Sendable {
    static let appGroup = "group.app.iwebclassroom.agent"
    private let defaults: UserDefaults
    private let settingsKey = "agent.settings.v1"
    private let rootCertificateKey = "agent.root-certificate.v1"

    init() {
        defaults = UserDefaults(suiteName: Self.appGroup) ?? .standard
    }

    func load() -> AgentSettings {
        guard let data = defaults.data(forKey: settingsKey),
              let value = try? JSONDecoder().decode(AgentSettings.self, from: data) else {
            let initial = AgentSettings.initial
            save(initial)
            return initial
        }
        return value
    }

    func save(_ settings: AgentSettings) {
        guard let data = try? JSONEncoder().encode(settings) else { return }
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

    private func rootCertificates() -> [String: Data] {
        guard let data = defaults.data(forKey: rootCertificateKey),
              let values = try? JSONDecoder().decode([String: Data].self, from: data) else {
            return [:]
        }
        return values
    }
}
