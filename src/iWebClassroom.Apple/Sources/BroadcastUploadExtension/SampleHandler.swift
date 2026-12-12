import CoreImage
import ReplayKit
import UIKit

final class SampleHandler: RPBroadcastSampleHandler, @unchecked Sendable {
    private let settingsStore = AgentSettingsStore()
    private let imageContext = CIContext()
    private let stateLock = NSLock()
    private var hub: ClassroomHubConnection?
    private var viewers: [UUID] = []
    private var publishesStudentScreen = false
    private var lastFrameTime = Date.distantPast
    private var previousJPEG: Data?

    override func broadcastStarted(withSetupInfo setupInfo: [String: NSObject]?) {
        guard let configuration = settingsStore.broadcastConfiguration(),
              let baseURL = URL(string: configuration.0.serverURL) else {
            finishBroadcastWithError(broadcastError("A aplicação ainda não está ligada ao servidor."))
            return
        }
        viewers = configuration.1
        publishesStudentScreen = configuration.2
        let rootCertificate = baseURL.host.flatMap { settingsStore.rootCertificate(for: $0) }
        let session: URLSession
        if configuration.0.connectionMode == .local, let rootCertificate {
            session = URLSession(
                configuration: .default,
                delegate: PinnedServerTrustDelegate(rootCertificate: rootCertificate),
                delegateQueue: nil
            )
        } else if configuration.0.connectionMode == .cloud {
            session = URLSession(configuration: .default)
        } else {
            finishBroadcastWithError(broadcastError("O certificado do servidor local não está disponível."))
            return
        }
        let connection = ClassroomHubConnection(baseURL: baseURL, session: session, settings: configuration.0)
        Task { [weak self] in
            do {
                try await connection.connect()
                self?.stateLock.withBroadcastLock { self?.hub = connection }
            } catch {
                self?.finishBroadcastWithError(self?.broadcastError(error.localizedDescription) ?? error)
            }
        }
    }

    override func broadcastFinished() {
        let currentHub = stateLock.withBroadcastLock { () -> ClassroomHubConnection? in
            let value = hub
            hub = nil
            return value
        }
        let targetViewers = viewers
        Task {
            try? await currentHub?.publishStopped(viewers: targetViewers)
            currentHub?.disconnect()
        }
    }

    override func processSampleBuffer(_ sampleBuffer: CMSampleBuffer, with sampleBufferType: RPSampleBufferType) {
        guard sampleBufferType == .video,
              Date().timeIntervalSince(lastFrameTime) >= 0.16,
              let pixelBuffer = CMSampleBufferGetImageBuffer(sampleBuffer),
              let currentHub = stateLock.withBroadcastLock({ hub }) else { return }
        lastFrameTime = Date()

        let input = CIImage(cvPixelBuffer: pixelBuffer)
        let scale = min(1, min(1024 / input.extent.width, 720 / input.extent.height))
        let output = input.transformed(by: CGAffineTransform(scaleX: scale, y: scale))
        guard let cgImage = imageContext.createCGImage(output, from: output.extent),
              let jpeg = UIImage(cgImage: cgImage).jpegData(compressionQuality: 0.44),
              jpeg.count <= 1_500_000 else { return }
        let shouldSend = stateLock.withBroadcastLock { () -> Bool in
            guard previousJPEG != jpeg else { return false }
            previousJPEG = jpeg
            return true
        }
        guard shouldSend else { return }

        let targetViewers = viewers
        let isStudentScreen = publishesStudentScreen
        Task {
            if isStudentScreen {
                try? await currentHub.publishStudentFrame(jpeg, viewers: targetViewers)
            } else {
                try? await currentHub.publishTeacherFrame(jpeg, viewers: targetViewers)
            }
        }
    }

    private func broadcastError(_ message: String) -> NSError {
        NSError(
            domain: "app.iwebclassroom.agent.broadcast",
            code: 1,
            userInfo: [NSLocalizedDescriptionKey: message]
        )
    }
}

private extension NSLock {
    func withBroadcastLock<T>(_ body: () -> T) -> T {
        lock()
        defer { unlock() }
        return body()
    }
}
