import Foundation
import Security

enum LocalServerError: LocalizedError {
    case invalidURL
    case certificateBootstrapFailed(Int)
    case invalidRootCertificate
    case untrustedServer
    case invalidResponse
    case server(Int, String)
    case notEnrolled
    case disconnected
    case cloudRequiresHTTPS
    case invalidSchoolIdentifier

    var errorDescription: String? {
        switch self {
        case .invalidURL: return "O endereço do servidor não é válido."
        case .certificateBootstrapFailed(let status): return "Não foi possível obter o certificado da escola (HTTP \(status))."
        case .invalidRootCertificate: return "O servidor não apresentou uma autoridade iWebClassroom válida."
        case .untrustedServer: return "O certificado HTTPS do servidor não é reconhecido."
        case .invalidResponse: return "O servidor devolveu uma resposta inválida."
        case .server(let status, let detail): return detail.isEmpty ? "Erro do servidor (HTTP \(status))." : detail
        case .notEnrolled: return "Este equipamento ainda não está registado."
        case .disconnected: return "A ligação ao servidor foi terminada."
        case .cloudRequiresHTTPS: return "O servidor iWebIT Cloud tem de usar um endereço HTTPS público."
        case .invalidSchoolIdentifier: return "Introduza um NIF válido para a escola."
        }
    }
}

enum ConnectionConfiguration {
    static func normalizeSchoolIdentifier(_ value: String) -> String {
        String(value.trimmingCharacters(in: .whitespacesAndNewlines)
            .filter { $0.isLetter || $0.isNumber })
            .uppercased()
    }

    static func validatedSchoolIdentifier(_ value: String) throws -> String {
        let normalized = normalizeSchoolIdentifier(value)
        guard (4...64).contains(normalized.count) else { throw LocalServerError.invalidSchoolIdentifier }
        return normalized
    }

    static func serverURL(from rawValue: String, mode: ServerConnectionMode) throws -> URL {
        let trimmed = rawValue.trimmingCharacters(in: .whitespacesAndNewlines)
        guard !trimmed.isEmpty else { throw LocalServerError.invalidURL }
        let candidate = trimmed.contains("://") ? trimmed : "https://\(trimmed)"
        guard var components = URLComponents(string: candidate), let host = components.host, !host.isEmpty else {
            throw LocalServerError.invalidURL
        }
        components.path = components.path == "/" ? "" : components.path
        components.query = nil
        components.fragment = nil
        if mode == .cloud {
            guard components.scheme?.lowercased() == "https", isPublicCloudHost(host) else {
                throw LocalServerError.cloudRequiresHTTPS
            }
            if components.port == 443 { components.port = nil }
        }
        guard let url = components.url else { throw LocalServerError.invalidURL }
        return url
    }

    private static func isPublicCloudHost(_ host: String) -> Bool {
        let lowered = host.lowercased()
        if lowered == "localhost" || lowered.hasSuffix(".local") { return false }
        let octets = lowered.split(separator: ".").compactMap { Int($0) }
        if octets.count == 4, octets.allSatisfy({ (0...255).contains($0) }) {
            if octets[0] == 10 || octets[0] == 127 { return false }
            if octets[0] == 192 && octets[1] == 168 { return false }
            if octets[0] == 172 && (16...31).contains(octets[1]) { return false }
            if octets[0] == 169 && octets[1] == 254 { return false }
        }
        return true
    }
}
enum ServerTrustEvaluator {
    static func evaluate(_ trust: SecTrust, rootCertificate: Data) -> Bool {
        guard let root = SecCertificateCreateWithData(nil, rootCertificate as CFData) else { return false }
        SecTrustSetAnchorCertificates(trust, [root] as CFArray)
        SecTrustSetAnchorCertificatesOnly(trust, true)
        var error: CFError?
        return SecTrustEvaluateWithError(trust, &error)
    }
}

final class PinnedServerTrustDelegate: NSObject, URLSessionDelegate, @unchecked Sendable {
    private let rootCertificate: Data

    init(rootCertificate: Data) {
        self.rootCertificate = rootCertificate
    }

    func urlSession(
        _ session: URLSession,
        didReceive challenge: URLAuthenticationChallenge,
        completionHandler: @escaping (URLSession.AuthChallengeDisposition, URLCredential?) -> Void
    ) {
        guard challenge.protectionSpace.authenticationMethod == NSURLAuthenticationMethodServerTrust,
              let trust = challenge.protectionSpace.serverTrust,
              ServerTrustEvaluator.evaluate(trust, rootCertificate: rootCertificate) else {
            completionHandler(.cancelAuthenticationChallenge, nil)
            return
        }
        completionHandler(.useCredential, URLCredential(trust: trust))
    }
}

struct LocalServerTrustBootstrapper: Sendable {
    private let settingsStore: AgentSettingsStore

    init(settingsStore: AgentSettingsStore) {
        self.settingsStore = settingsStore
    }

    func ensureTrusted(
        configuredURL: URL,
        authorizationHeaders: [String: String]
    ) async throws -> (secureURL: URL, rootCertificate: Data) {
        let secureURL = try Self.secureURL(from: configuredURL)
        if let host = secureURL.host, let existing = settingsStore.rootCertificate(for: host) {
            return (secureURL, existing)
        }

        guard var components = URLComponents(url: secureURL, resolvingAgainstBaseURL: false) else {
            throw LocalServerError.invalidURL
        }
        components.scheme = "http"
        components.port = 7080
        components.path = "/api/v1/certificate/root"
        components.query = nil
        guard let bootstrapURL = components.url else { throw LocalServerError.invalidURL }

        var request = URLRequest(url: bootstrapURL)
        request.timeoutInterval = 15
        request.setValue("application/pkix-cert", forHTTPHeaderField: "Accept")
        authorizationHeaders.forEach { request.setValue($0.value, forHTTPHeaderField: $0.key) }
        let (certificateData, response) = try await URLSession.shared.data(for: request)
        guard let http = response as? HTTPURLResponse, http.statusCode == 200 else {
            throw LocalServerError.certificateBootstrapFailed((response as? HTTPURLResponse)?.statusCode ?? 0)
        }
        guard let certificate = SecCertificateCreateWithData(nil, certificateData as CFData),
              let subject = SecCertificateCopySubjectSummary(certificate) as String?,
              subject.localizedCaseInsensitiveContains("iWebClassroom Local School CA"),
              let host = secureURL.host else {
            throw LocalServerError.invalidRootCertificate
        }
        settingsStore.saveRootCertificate(certificateData, for: host)
        return (secureURL, certificateData)
    }

    static func secureURL(from configuredURL: URL) throws -> URL {
        guard var components = URLComponents(url: configuredURL, resolvingAgainstBaseURL: false),
              components.host != nil else { throw LocalServerError.invalidURL }
        components.scheme = "https"
        if components.port == nil || components.port == 7080 {
            components.port = 7443
        }
        components.path = ""
        components.query = nil
        components.fragment = nil
        guard let result = components.url else { throw LocalServerError.invalidURL }
        return result
    }
}
