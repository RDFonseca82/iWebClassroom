import Foundation

struct AgentAPIClient: Sendable {
    let baseURL: URL
    let session: URLSession
    let settings: AgentSettings?

    private let encoder = JSONEncoder()
    private let decoder = JSONDecoder()

    func enroll(_ requestBody: EnrollmentRequest) async throws -> EnrollmentResponse {
        try await send("/api/v1/enrollment", method: "POST", body: requestBody, authenticated: false)
    }

    func profile() async throws -> AgentSummary {
        try await send("/api/v1/agent/profile", method: "GET", body: Optional<Int>.none)
    }

    func activeLesson() async throws -> LessonSessionSummary? {
        guard let url = URL(string: "/api/v1/agent/lesson", relativeTo: baseURL)?.absoluteURL else {
            throw LocalServerError.invalidURL
        }
        var request = URLRequest(url: url)
        request.httpMethod = "GET"
        request.timeoutInterval = 20
        request.setValue("application/json", forHTTPHeaderField: "Accept")
        request.setValue(Locale.current.identifier, forHTTPHeaderField: "Accept-Language")
        addAgentHeaders(to: &request)

        let (data, response) = try await session.data(for: request)
        guard let http = response as? HTTPURLResponse else { throw LocalServerError.invalidResponse }
        if http.statusCode == 204 { return nil }
        guard (200..<300).contains(http.statusCode) else {
            let detail = (try? JSONSerialization.jsonObject(with: data) as? [String: Any])
                .flatMap { ($0["error"] ?? $0["detail"]) as? String } ?? ""
            throw LocalServerError.server(http.statusCode, detail)
        }
        return try decoder.decode(LessonSessionSummary.self, from: data)
    }

    func updateCapabilities(_ capabilities: AgentCapabilitiesRequest) async throws {
        let _: EmptyResponse = try await send(
            "/api/v1/agent/capabilities",
            method: "PUT",
            body: capabilities,
            acceptsEmptyResponse: true
        )
    }

    func resolveRoom(code: String, studentName: String) async throws -> ResolveRoomResponse {
        try await send(
            "/api/v1/rooms/resolve",
            method: "POST",
            body: ResolveRoomRequest(code: code, studentName: studentName)
        )
    }

    func roam(handoffToken: String, clientPlatform: String) async throws -> RoamingJoinResponse {
        try await send(
            "/api/v1/rooms/roam",
            method: "POST",
            body: RoamingJoinRequest(handoffToken: handoffToken, clientPlatform: clientPlatform),
            authenticated: false,
            extraHeaders: ["X-Room-Handoff": handoffToken]
        )
    }

    func reportMedia(
        lessonId: UUID,
        mediaId: UUID,
        report: MediaDeliveryReport
    ) async throws {
        let _: EmptyResponse = try await send(
            "/api/v1/agent/media/\(lessonId.uuidString)/\(mediaId.uuidString)/status",
            method: "POST",
            body: report,
            acceptsEmptyResponse: true
        )
    }

    func uploadLogs(_ entries: [AgentLogEntry]) async throws -> Int {
        let response: AgentLogAcceptedResponse = try await send(
            "/api/v1/agent/logs",
            method: "POST",
            body: AgentLogUploadRequest(entries: entries)
        )
        return response.accepted
    }

    func uploadUsage(_ snapshot: AgentUsageSnapshot) async throws {
        let _: EmptyResponse = try await send(
            "/api/v1/agent/statistics",
            method: "POST",
            body: snapshot,
            acceptsEmptyResponse: true
        )
    }

    func authenticatedRequest(path: String) throws -> URLRequest {
        guard let url = URL(string: path, relativeTo: baseURL)?.absoluteURL else {
            throw LocalServerError.invalidURL
        }
        var request = URLRequest(url: url)
        addAgentHeaders(to: &request)
        return request
    }

    private func send<Response: Decodable, Body: Encodable>(
        _ path: String,
        method: String,
        body: Body?,
        authenticated: Bool = true,
        extraHeaders: [String: String] = [:],
        acceptsEmptyResponse: Bool = false
    ) async throws -> Response {
        guard let url = URL(string: path, relativeTo: baseURL)?.absoluteURL else {
            throw LocalServerError.invalidURL
        }
        var request = URLRequest(url: url)
        request.httpMethod = method
        request.timeoutInterval = 20
        request.setValue("application/json", forHTTPHeaderField: "Accept")
        request.setValue(Locale.current.identifier, forHTTPHeaderField: "Accept-Language")
        if authenticated { addAgentHeaders(to: &request) }
        extraHeaders.forEach { request.setValue($0.value, forHTTPHeaderField: $0.key) }
        if let body {
            request.setValue("application/json", forHTTPHeaderField: "Content-Type")
            request.httpBody = try encoder.encode(body)
        }

        let (data, response) = try await session.data(for: request)
        guard let http = response as? HTTPURLResponse else { throw LocalServerError.invalidResponse }
        guard (200..<300).contains(http.statusCode) else {
            let detail = (try? JSONSerialization.jsonObject(with: data) as? [String: Any])
                .flatMap { ($0["error"] ?? $0["detail"]) as? String } ?? ""
            throw LocalServerError.server(http.statusCode, detail)
        }
        if data.isEmpty && acceptsEmptyResponse {
            guard let empty = EmptyResponse() as? Response else { throw LocalServerError.invalidResponse }
            return empty
        }
        return try decoder.decode(Response.self, from: data)
    }

    private func addAgentHeaders(to request: inout URLRequest) {
        guard let settings, let agentId = settings.agentId else { return }
        request.setValue(agentId.uuidString, forHTTPHeaderField: "X-Agent-Id")
        request.setValue(settings.agentToken, forHTTPHeaderField: "X-Agent-Token")
    }
}

private struct EmptyResponse: Codable {
    init() {}
}
