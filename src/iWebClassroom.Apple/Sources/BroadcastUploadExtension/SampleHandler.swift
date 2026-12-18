import CoreImage
import ReplayKit
import UIKit
import UserNotifications

final class SampleHandler: RPBroadcastSampleHandler, @unchecked Sendable {
    private let settingsStore = AgentSettingsStore()
    private let imageContext = CIContext()
    private let stateLock = NSLock()
    private var hub: ClassroomHubConnection?
    private var reconnectTask: Task<Void, Never>?
    private var broadcastActive = false
    private var viewers: [UUID] = []
    private var publishesStudentScreen = false
    private var lastFrameTime = Date.distantPast
    private var lastHeartbeatTime = Date.distantPast
    private var previousJPEG: Data?
    private var sessionRevision = 0
    private var screenNotificationShown = false

    override func broadcastStarted(withSetupInfo setupInfo: [String: NSObject]?) {
        guard let configuration = settingsStore.broadcastConfiguration(),
              URL(string: configuration.0.serverURL) != nil else {
            finishBroadcastWithError(
                broadcastError(settingsStore.broadcastConfigurationFailureMessage())
            )
            return
        }
        viewers = configuration.1
        publishesStudentScreen = configuration.2
        sessionRevision = settingsStore.broadcastSessionRevision()
        if configuration.0.connectionMode == .local,
           let host = URL(string: configuration.0.serverURL)?.host,
           settingsStore.rootCertificate(for: host) == nil {
            finishBroadcastWithError(broadcastError("O certificado do servidor local não está disponível."))
            return
        }

        stateLock.withBroadcastLock { broadcastActive = true }
        settingsStore.markBroadcastActive(true)
        reconnectTask = Task { [weak self] in
            await self?.maintainConnection()
        }
    }

    override func broadcastFinished() {
        stateLock.withBroadcastLock { broadcastActive = false }
        reconnectTask?.cancel()
        reconnectTask = nil
        settingsStore.markBroadcastActive(false)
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
              let currentHub = stateLock.withBroadcastLock({ hub }) else { return }
        lastFrameTime = Date()
        if Date().timeIntervalSince(lastHeartbeatTime) >= 5 {
            lastHeartbeatTime = Date()
            settingsStore.markBroadcastActive(true, now: lastHeartbeatTime)
        }

        let broadcastTarget = stateLock.withBroadcastLock { (viewers, publishesStudentScreen) }
        // An empty viewer list is the supported iPadOS classroom-presence mode. ReplayKit keeps
        // the authenticated WebSocket alive while the student works in another app, without
        // uploading screen frames until the teacher explicitly requests them.
        guard !broadcastTarget.0.isEmpty,
              let pixelBuffer = CMSampleBufferGetImageBuffer(sampleBuffer) else { return }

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

        let targetViewers = broadcastTarget.0
        let isStudentScreen = broadcastTarget.1
        Task {
            do {
                if isStudentScreen {
                    try await currentHub.publishStudentFrame(jpeg, viewers: targetViewers)
                } else {
                    try await currentHub.publishTeacherFrame(jpeg, viewers: targetViewers)
                }
            } catch {
                self.invalidate(currentHub)
            }
        }
    }

    private func maintainConnection() async {
        while !Task.isCancelled, stateLock.withBroadcastLock({ broadcastActive }) {
            let latestRevision = settingsStore.broadcastSessionRevision()
            if latestRevision != sessionRevision {
                sessionRevision = latestRevision
                let previous = stateLock.withBroadcastLock { () -> ClassroomHubConnection? in
                    let value = hub
                    hub = nil
                    return value
                }
                previous?.disconnect()
            }
            if stateLock.withBroadcastLock({ hub }) == nil,
               let configuration = settingsStore.broadcastConfiguration() {
                do {
                    let connection = try makeConnection(settings: configuration.0)
                    connection.onCommand = { [weak self] command in
                        self?.handle(command)
                    }
                    connection.onScreenFrame = { [weak self] frame in
                        self?.settingsStore.saveReceivedScreenFrame(frame)
                        guard let self, !self.screenNotificationShown else { return }
                        self.screenNotificationShown = true
                        self.notify(
                            title: "Ecrã do professor",
                            message: "O professor está a partilhar o ecrã. Toque para abrir o iWebClassroom."
                        )
                    }
                    connection.onScreenStopped = { [weak self] in
                        self?.settingsStore.saveReceivedScreenFrame(nil)
                        self?.screenNotificationShown = false
                    }
                    connection.onLessonEnded = { [weak self] _ in
                        guard let self else { return }
                        self.updateViewers([], studentScreen: false)
                        self.settingsStore.clearBackgroundPresentation()
                        self.settingsStore.updateBroadcastSession(self.settingsStore.load())
                    }
                    connection.onDocumentsChanged = { [weak self] _ in
                        self?.notify(
                            title: "Ficheiros da aula",
                            message: "O professor atualizou os ficheiros. Abra o iWebClassroom para consultar."
                        )
                    }
                    connection.onStateChanged = { [weak self, weak connection] state in
                        guard state != "connected", let connection else { return }
                        self?.invalidate(connection)
                    }
                    try await connection.connect()
                    let keepConnection = stateLock.withBroadcastLock { () -> Bool in
                        guard broadcastActive else { return false }
                        hub = connection
                        return true
                    }
                    if !keepConnection { connection.disconnect() }
                } catch {
                    // ReplayKit owns this process while broadcasting. Keep the broadcast alive
                    // and retry the same authenticated classroom connection after a short delay.
                }
            }
            if stateLock.withBroadcastLock({ broadcastActive }) {
                settingsStore.markBroadcastActive(true)
            }
            try? await Task.sleep(for: .seconds(3))
        }
    }

    private func handle(_ command: ClassroomCommand) {
        switch command.kind {
        case .startScreenShare:
            updateViewers(command.payload["viewerAgentIds"]?.uuidArray ?? [], studentScreen: false)
        case .startStudentView:
            updateViewers(command.payload["viewerAgentIds"]?.uuidArray ?? [], studentScreen: true)
        case .stopScreenShare, .stopStudentView:
            updateViewers([], studentScreen: false)
        case .showMessage:
            notify(
                title: "Mensagem do professor",
                message: command.payload["message"]?.stringValue ?? ""
            )
        case .startBlackout, .showMedia, .launchApplication:
            if command.kind == .startBlackout {
                settingsStore.setPendingBlackout(true)
                notify(
                    title: "Atenção ao Professor",
                    message: "O professor bloqueou os ecrãs. Toque para abrir o iWebClassroom."
                )
            } else {
                notify(
                    title: "Ação do professor",
                    message: "Abra o iWebClassroom para continuar a atividade da aula."
                )
            }
        case .stopBlackout:
            settingsStore.setPendingBlackout(false)
        case .stopMedia:
            break
        case .checkForUpdate:
            break
        }
    }

    private func updateViewers(_ newViewers: [UUID], studentScreen: Bool) {
        stateLock.withBroadcastLock {
            viewers = newViewers
            publishesStudentScreen = studentScreen
            previousJPEG = nil
        }
    }

    private func notify(title: String, message: String) {
        let content = UNMutableNotificationContent()
        content.title = title
        content.body = message
        content.sound = .default
        let request = UNNotificationRequest(
            identifier: "classroom-\(UUID().uuidString)",
            content: content,
            trigger: nil
        )
        UNUserNotificationCenter.current().add(request, withCompletionHandler: nil)
    }

    private func makeConnection(settings: AgentSettings) throws -> ClassroomHubConnection {
        guard let baseURL = URL(string: settings.serverURL) else {
            throw broadcastError("O endereço do servidor deixou de ser válido.")
        }
        let session: URLSession
        if settings.connectionMode == .local {
            guard let host = baseURL.host,
                  let rootCertificate = settingsStore.rootCertificate(for: host) else {
                throw broadcastError("O certificado do servidor local não está disponível.")
            }
            session = URLSession(
                configuration: .default,
                delegate: PinnedServerTrustDelegate(rootCertificate: rootCertificate),
                delegateQueue: nil
            )
        } else {
            session = URLSession(configuration: .default)
        }
        return ClassroomHubConnection(baseURL: baseURL, session: session, settings: settings)
    }

    private func invalidate(_ connection: ClassroomHubConnection) {
        let shouldDisconnect = stateLock.withBroadcastLock { () -> Bool in
            guard hub === connection else { return false }
            hub = nil
            return true
        }
        if shouldDisconnect { connection.disconnect() }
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
