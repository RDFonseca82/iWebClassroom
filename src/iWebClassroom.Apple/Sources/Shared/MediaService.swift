import CryptoKit
import Foundation

struct MediaService: Sendable {
    let api: AgentAPIClient

    func download(command: ClassroomCommand) async throws -> MediaPresentation {
        guard let mediaIdRaw = command.payload["mediaId"]?.stringValue,
              let lessonIdRaw = command.payload["lessonId"]?.stringValue,
              let mediaId = UUID(uuidString: mediaIdRaw),
              let lessonId = UUID(uuidString: lessonIdRaw),
              let downloadURL = command.payload["downloadUrl"]?.stringValue else {
            throw LocalServerError.invalidResponse
        }
        let expectedHash = command.payload["sha256"]?.stringValue?.lowercased() ?? ""
        let originalName = command.payload["fileName"]?.stringValue ?? "media.bin"
        let fileName = URL(fileURLWithPath: originalName).lastPathComponent
        let contentType = command.payload["contentType"]?.stringValue ?? "application/octet-stream"
        let expectedSize = Int64(command.payload["fileSize"]?.intValue ?? 0)

        try? await api.reportMedia(
            lessonId: lessonId,
            mediaId: mediaId,
            report: MediaDeliveryReport(status: "downloading", bytesReceived: 0, totalBytes: expectedSize, error: nil)
        )
        do {
            var request = try api.authenticatedRequest(path: downloadURL)
            request.timeoutInterval = 600
            let (temporaryURL, response) = try await api.session.download(for: request)
            guard let http = response as? HTTPURLResponse, (200..<300).contains(http.statusCode) else {
                throw LocalServerError.server((response as? HTTPURLResponse)?.statusCode ?? 0, "")
            }
            let data = try Data(contentsOf: temporaryURL, options: .mappedIfSafe)
            let actualHash = SHA256.hash(data: data).map { String(format: "%02x", $0) }.joined()
            guard expectedHash.isEmpty || actualHash == expectedHash else {
                throw LocalServerError.server(422, "A assinatura SHA-256 do conteúdo não corresponde.")
            }

            let directory = FileManager.default.urls(for: .cachesDirectory, in: .userDomainMask)[0]
                .appendingPathComponent("iWebClassroom/Media", isDirectory: true)
            try FileManager.default.createDirectory(at: directory, withIntermediateDirectories: true)
            let destination = directory.appendingPathComponent("\(UUID().uuidString)-\(fileName)")
            try? FileManager.default.removeItem(at: destination)
            try FileManager.default.moveItem(at: temporaryURL, to: destination)
            let received = Int64(data.count)
            try? await api.reportMedia(
                lessonId: lessonId,
                mediaId: mediaId,
                report: MediaDeliveryReport(
                    status: "displayed",
                    bytesReceived: received,
                    totalBytes: max(received, expectedSize),
                    error: nil
                )
            )
            return MediaPresentation(id: mediaId, lessonId: lessonId, fileURL: destination, contentType: contentType)
        } catch {
            try? await api.reportMedia(
                lessonId: lessonId,
                mediaId: mediaId,
                report: MediaDeliveryReport(
                    status: "failed",
                    bytesReceived: 0,
                    totalBytes: expectedSize,
                    error: error.localizedDescription
                )
            )
            throw error
        }
    }
}
