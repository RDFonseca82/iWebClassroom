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

    func lessonDocuments(lessonId: UUID) async throws -> [LessonDocumentSummary] {
        try await send(
            "/api/v1/agent/lessons/\(lessonId.uuidString)/documents",
            method: "GET",
            body: Optional<Int>.none
        )
    }

    func downloadDocument(lessonId: UUID, document: LessonDocumentSummary) async throws -> URL {
        var request = try authenticatedRequest(
            path: "/api/v1/agent/lessons/\(lessonId.uuidString)/documents/\(document.documentId.uuidString)"
        )
        request.httpMethod = "GET"
        request.timeoutInterval = 600
        request.setValue(Locale.current.identifier, forHTTPHeaderField: "Accept-Language")
        let (temporaryURL, response) = try await session.download(for: request)
        try validate(response: response, data: nil)

        let directory = FileManager.default.temporaryDirectory
            .appendingPathComponent("iWebClassroom-Documents", isDirectory: true)
        try FileManager.default.createDirectory(at: directory, withIntermediateDirectories: true)
        let destination = directory.appendingPathComponent(
            "\(document.documentId.uuidString)-\(document.fileName.safeFileName)"
        )
        try? FileManager.default.removeItem(at: destination)
        try FileManager.default.moveItem(at: temporaryURL, to: destination)
        return destination
    }

    func uploadDocument(lessonId: UUID, fileURL: URL) async throws {
        let boundary = "iWebClassroom-\(UUID().uuidString)"
        let bodyURL = FileManager.default.temporaryDirectory
            .appendingPathComponent("\(UUID().uuidString).multipart")
        defer { try? FileManager.default.removeItem(at: bodyURL) }
        FileManager.default.createFile(atPath: bodyURL.path, contents: nil)
        let output = try FileHandle(forWritingTo: bodyURL)
        defer { try? output.close() }

        let name = fileURL.lastPathComponent.safeFileName
        let prefix =
            "--\(boundary)\r\n" +
            "Content-Disposition: form-data; name=\"document\"; filename=\"\(name)\"\r\n" +
            "Content-Type: application/octet-stream\r\n\r\n"
        try output.write(contentsOf: Data(prefix.utf8))
        let input = try FileHandle(forReadingFrom: fileURL)
        defer { try? input.close() }
        while let chunk = try input.read(upToCount: 128 * 1024), !chunk.isEmpty {
            try output.write(contentsOf: chunk)
        }
        try output.write(contentsOf: Data("\r\n--\(boundary)--\r\n".utf8))
        try output.synchronize()

        var request = try authenticatedRequest(
            path: "/api/v1/agent/lessons/\(lessonId.uuidString)/documents"
        )
        request.httpMethod = "POST"
        request.timeoutInterval = 600
        request.setValue("multipart/form-data; boundary=\(boundary)", forHTTPHeaderField: "Content-Type")
        request.setValue(Locale.current.identifier, forHTTPHeaderField: "Accept-Language")
        let (data, response) = try await session.upload(for: request, fromFile: bodyURL)
        try validate(response: response, data: data)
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

    private func validate(response: URLResponse, data: Data?) throws {
        guard let http = response as? HTTPURLResponse else { throw LocalServerError.invalidResponse }
        guard (200..<300).contains(http.statusCode) else {
            let detail = data.flatMap {
                (try? JSONSerialization.jsonObject(with: $0) as? [String: Any])
                    .flatMap { ($0["error"] ?? $0["detail"]) as? String }
            } ?? ""
            throw LocalServerError.server(http.statusCode, detail)
        }
    }
}

private extension String {
    var safeFileName: String {
        let invalid = CharacterSet(charactersIn: "/\\:\n\r\t")
        return components(separatedBy: invalid).filter { !$0.isEmpty }.joined(separator: "_")
    }
}

private struct EmptyResponse: Codable {
    init() {}
}
