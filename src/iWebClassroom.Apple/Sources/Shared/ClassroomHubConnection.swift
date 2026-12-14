import Foundation

final class ClassroomHubConnection: @unchecked Sendable {
    typealias CommandHandler = @Sendable (ClassroomCommand) async -> Void
    typealias FrameHandler = @Sendable (Data) async -> Void
    typealias StateHandler = @Sendable (String) async -> Void

    var onCommand: CommandHandler?
    var onScreenFrame: FrameHandler?
    var onScreenStopped: (@Sendable () async -> Void)?
    var onLessonEnded: (@Sendable (UUID) async -> Void)?
    var onDocumentsChanged: (@Sendable (UUID) async -> Void)?
    var onStateChanged: StateHandler?

    private let baseURL: URL
    private let session: URLSession
    private let settings: AgentSettings
    private let stateLock = NSLock()
    private var socket: URLSessionWebSocketTask?
    private var receiveTask: Task<Void, Never>?
    private var pingTask: Task<Void, Never>?
    private var invocationSequence = 0

    static let pingFrame = "{\"type\":6}\u{001e}"

    init(baseURL: URL, session: URLSession, settings: AgentSettings) {
        self.baseURL = baseURL
        self.session = session
        self.settings = settings
    }

    func connect() async throws {
        guard settings.agentId != nil else { throw LocalServerError.notEnrolled }
        var negotiate = URLRequest(url: try hubURL(path: "/hubs/classroom/negotiate?negotiateVersion=1", webSocket: false))
        negotiate.httpMethod = "POST"
        Self.authenticationHeaders(settings: settings).forEach {
            negotiate.setValue($0.value, forHTTPHeaderField: $0.key)
        }
        negotiate.setValue(Locale.current.identifier, forHTTPHeaderField: "Accept-Language")
        let (data, response) = try await session.data(for: negotiate)
        guard let http = response as? HTTPURLResponse, (200..<300).contains(http.statusCode),
              let object = try JSONSerialization.jsonObject(with: data) as? [String: Any],
              let connectionToken = object["connectionToken"] as? String else {
            throw LocalServerError.invalidResponse
        }

        var components = URLComponents(url: try hubURL(path: "/hubs/classroom", webSocket: true), resolvingAgainstBaseURL: false)
        components?.queryItems = [URLQueryItem(name: "id", value: connectionToken)]
        guard let webSocketURL = components?.url else { throw LocalServerError.invalidURL }
        var request = URLRequest(url: webSocketURL)
        Self.authenticationHeaders(settings: settings).forEach {
            request.setValue($0.value, forHTTPHeaderField: $0.key)
        }
        request.setValue(Locale.current.identifier, forHTTPHeaderField: "Accept-Language")

        let newSocket = session.webSocketTask(with: request)
        stateLock.withLock { socket = newSocket }
        newSocket.resume()
        try await newSocket.send(.string("{\"protocol\":\"json\",\"version\":1}\u{001e}"))
        receiveTask = Task { [weak self] in await self?.receiveLoop(newSocket) }
        pingTask = Task { [weak self, weak newSocket] in
            while !Task.isCancelled {
                try? await Task.sleep(for: .seconds(10))
                guard !Task.isCancelled, let self, let newSocket else { return }
                do {
                    try await newSocket.send(.string(Self.pingFrame))
                } catch {
                    await self.onStateChanged?("disconnected")
                    return
                }
            }
        }
        await onStateChanged?("connected")
    }

    static func authenticationHeaders(settings: AgentSettings) -> [String: String] {
        guard let agentId = settings.agentId else { return [:] }
        return [
            "X-Agent-Id": agentId.uuidString,
            "X-Agent-Token": settings.agentToken
        ]
    }

    func disconnect() {
        receiveTask?.cancel()
        receiveTask = nil
        pingTask?.cancel()
        pingTask = nil
        stateLock.withLock {
            socket?.cancel(with: .goingAway, reason: nil)
            socket = nil
        }
    }

    func publishTeacherFrame(_ jpeg: Data, viewers: [UUID]) async throws {
        try await invoke("PublishScreenFrame", arguments: [jpeg.base64EncodedString(), viewers.map(\.uuidString)])
    }

    func publishStudentFrame(_ jpeg: Data, viewers: [UUID]) async throws {
        try await invoke("PublishStudentScreenFrame", arguments: [jpeg.base64EncodedString(), viewers.map(\.uuidString)])
    }

    func publishStopped(viewers: [UUID]) async throws {
        try await invoke("PublishScreenStopped", arguments: [viewers.map(\.uuidString)])
    }

    private func invoke(_ target: String, arguments: [Any]) async throws {
        let activeSocket = stateLock.withLock { socket }
        guard let activeSocket else { throw LocalServerError.disconnected }
        let invocationId = stateLock.withLock {
            invocationSequence += 1
            return String(invocationSequence)
        }
        let payload: [String: Any] = [
            "type": 1,
            "invocationId": invocationId,
            "target": target,
            "arguments": arguments
        ]
        let data = try JSONSerialization.data(withJSONObject: payload)
        guard let text = String(data: data, encoding: .utf8) else { throw LocalServerError.invalidResponse }
        try await activeSocket.send(.string(text + "\u{001e}"))
    }

    private func receiveLoop(_ activeSocket: URLSessionWebSocketTask) async {
        do {
            while !Task.isCancelled {
                let message = try await activeSocket.receive()
                let text: String
                switch message {
                case .string(let value): text = value
                case .data(let value): text = String(decoding: value, as: UTF8.self)
                @unknown default: continue
                }
                for record in text.split(separator: "\u{001e}", omittingEmptySubsequences: true) {
                    await process(String(record))
                }
            }
        } catch {
            if !Task.isCancelled { await onStateChanged?("disconnected") }
        }
    }

    private func process(_ record: String) async {
        guard let data = record.data(using: .utf8),
              let object = try? JSONSerialization.jsonObject(with: data) as? [String: Any],
              let type = object["type"] as? Int,
              type == 1,
              let target = object["target"] as? String,
              let arguments = object["arguments"] as? [Any] else { return }

        switch target {
        case "ReceiveCommand":
            guard let commandObject = arguments.first,
                  JSONSerialization.isValidJSONObject(commandObject),
                  let commandData = try? JSONSerialization.data(withJSONObject: commandObject),
                  let command = try? JSONDecoder().decode(ClassroomCommand.self, from: commandData) else { return }
            await onCommand?(command)
        case "ScreenFrame":
            guard let encoded = arguments.first as? String, let frame = Data(base64Encoded: encoded) else { return }
            await onScreenFrame?(frame)
        case "ScreenStopped":
            await onScreenStopped?()
        case "LessonEnded":
            guard let lessonId = Self.lessonEndedIdentifier(target: target, arguments: arguments) else { return }
            await onLessonEnded?(lessonId)
        case "DocumentsChanged":
            guard let lessonId = Self.documentsChangedIdentifier(
                target: target,
                arguments: arguments
            ) else { return }
            await onDocumentsChanged?(lessonId)
        default:
            break
        }
    }

    static func lessonEndedIdentifier(target: String, arguments: [Any]) -> UUID? {
        guard target == "LessonEnded",
              let rawIdentifier = arguments.first as? String else { return nil }
        return UUID(uuidString: rawIdentifier)
    }

    static func documentsChangedIdentifier(target: String, arguments: [Any]) -> UUID? {
        guard target == "DocumentsChanged",
              let rawIdentifier = arguments.first as? String else { return nil }
        return UUID(uuidString: rawIdentifier)
    }

    private func hubURL(path: String, webSocket: Bool) throws -> URL {
        guard var components = URLComponents(url: baseURL, resolvingAgainstBaseURL: false) else {
            throw LocalServerError.invalidURL
        }
        let pathParts = path.split(separator: "?", maxSplits: 1, omittingEmptySubsequences: false)
        if webSocket { components.scheme = components.scheme == "https" ? "wss" : "ws" }
        components.path = String(pathParts[0])
        components.percentEncodedQuery = pathParts.count == 2 ? String(pathParts[1]) : nil
        guard let url = components.url else { throw LocalServerError.invalidURL }
        return url
    }
}

private extension NSLock {
    func withLock<T>(_ body: () throws -> T) rethrows -> T {
        lock()
        defer { unlock() }
        return try body()
    }
}
