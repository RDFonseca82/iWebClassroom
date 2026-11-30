import Foundation

actor AgentTelemetryStore {
    private struct Document: Codable {
        var logs: [AgentLogEntry]
        var usage: [String: AgentUsageSnapshot]
        var lastUpload: Date?
    }

    private let defaults = UserDefaults(suiteName: AgentSettingsStore.appGroup) ?? .standard
    private let key = "agent.telemetry.v1"
    private var document: Document

    init() {
        if let data = defaults.data(forKey: key),
           let existing = try? JSONDecoder.telemetry.decode(Document.self, from: data) {
            document = existing
        } else {
            document = Document(logs: [], usage: [:], lastUpload: nil)
        }
    }

    func recordStart() {
        let date = Self.today()
        let current = document.usage[date] ?? AgentUsageSnapshot(date: date, processStarts: 0, connectedSeconds: 0)
        document.usage[date] = AgentUsageSnapshot(
            date: date,
            processStarts: current.processStarts + 1,
            connectedSeconds: current.connectedSeconds
        )
        log(level: "Information", category: "Lifecycle", code: "agent_started", message: "Apple agent started.")
        persist()
    }

    func recordConnected(seconds: Int64) {
        guard seconds > 0 else { return }
        let date = Self.today()
        let current = document.usage[date] ?? AgentUsageSnapshot(date: date, processStarts: 0, connectedSeconds: 0)
        document.usage[date] = AgentUsageSnapshot(
            date: date,
            processStarts: current.processStarts,
            connectedSeconds: min(172_800, current.connectedSeconds + seconds)
        )
        prune()
        persist()
    }

    func information(category: String, code: String, message: String) {
        log(level: "Information", category: category, code: code, message: message)
        persist()
    }

    func warning(category: String, code: String, message: String, error: Error? = nil) {
        log(
            level: "Warning",
            category: category,
            code: code,
            message: message,
            exception: error?.localizedDescription
        )
        persist()
    }

    func uploadIfDue(using api: AgentAPIClient, force: Bool = false) async {
        if !force, let lastUpload = document.lastUpload, Date().timeIntervalSince(lastUpload) < 300 { return }
        do {
            let batch = Array(document.logs.prefix(250))
            if !batch.isEmpty {
                _ = try await api.uploadLogs(batch)
                let uploaded = Set(batch.map(\.id))
                document.logs.removeAll { uploaded.contains($0.id) }
            }
            for snapshot in document.usage.values.sorted(by: { $0.date < $1.date }) {
                try await api.uploadUsage(snapshot)
            }
            document.lastUpload = Date()
            persist()
        } catch {
            // Telemetry never interrupts classroom operation; it retries on the next cycle.
        }
    }

    private func log(
        level: String,
        category: String,
        code: String,
        message: String,
        exception: String? = nil
    ) {
        document.logs.append(AgentLogEntry(
            id: UUID(),
            occurredAtUTC: Date(),
            level: level,
            componentVersion: Bundle.main.infoDictionary?["CFBundleShortVersionString"] as? String,
            category: String(category.prefix(200)),
            eventCode: String(code.prefix(100)),
            message: String(message.prefix(4000)),
            exception: exception.map { String($0.prefix(12000)) }
        ))
        if document.logs.count > 2_000 {
            document.logs.removeFirst(document.logs.count - 2_000)
        }
    }

    private func prune() {
        let calendar = Calendar.current
        let cutoff = calendar.date(byAdding: .day, value: -7, to: Date()) ?? Date()
        let cutoffString = Self.dayString(cutoff)
        document.usage = document.usage.filter { $0.key >= cutoffString }
    }

    private func persist() {
        defaults.set(try? JSONEncoder.telemetry.encode(document), forKey: key)
    }

    private static func today() -> String { dayString(Date()) }

    private static func dayString(_ date: Date) -> String {
        let parts = Calendar.current.dateComponents([.year, .month, .day], from: date)
        return String(format: "%04d-%02d-%02d", parts.year ?? 0, parts.month ?? 0, parts.day ?? 0)
    }
}

private extension JSONEncoder {
    static var telemetry: JSONEncoder {
        let encoder = JSONEncoder()
        encoder.dateEncodingStrategy = .iso8601
        return encoder
    }
}

private extension JSONDecoder {
    static var telemetry: JSONDecoder {
        let decoder = JSONDecoder()
        decoder.dateDecodingStrategy = .iso8601
        return decoder
    }
}
