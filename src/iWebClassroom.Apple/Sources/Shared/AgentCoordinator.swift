import Combine
import Foundation

#if os(macOS)
import AppKit
#elseif os(iOS)
import UIKit
#endif

@MainActor
final class AgentCoordinator: ObservableObject {
    @Published private(set) var settings: AgentSettings
    @Published private(set) var profile: AgentSummary?
    @Published private(set) var activeLesson: LessonSessionSummary?
    @Published private(set) var lessonDocuments: [LessonDocumentSummary] = []
    @Published private(set) var downloadedDocuments: [UUID: URL] = [:]
    @Published private(set) var documentActivity = ""
    @Published private(set) var connectionState = "disconnected"
    @Published private(set) var isReplayKitBroadcasting = false
    @Published var serverAddress: String
    @Published var connectionMode: ServerConnectionMode
    @Published var schoolIdentifier: String
    @Published var displayName: String
    @Published var enrollmentCode = ""
    @Published var roomCode = ""
    @Published var studentName = ""
    @Published var alert: AgentAlert?
    @Published var receivedScreenFrame: Data?
    @Published var blackout = false
    @Published var media: MediaPresentation?
    @Published var activity = ""
    @Published var broadcastAuthorizationRequested = false

    private let settingsStore = AgentSettingsStore()
    private let telemetry = AgentTelemetryStore()
    private lazy var bootstrapper = LocalServerTrustBootstrapper(settingsStore: settingsStore)
    private var api: AgentAPIClient?
    private var hub: ClassroomHubConnection?
    private var refreshTask: Task<Void, Never>?
    private var isConnecting = false
    private var activeConnectionSettings: AgentSettings?
    private var activeViewers: [UUID] = []
    private var activeCapturePublishesStudentScreen = false
    private(set) var rootCertificate: Data?

    #if os(macOS)
    private let screenCapture = MacScreenCaptureService()
    private let blackoutController = MacBlackoutController()
    #endif

    init() {
        let loaded = settingsStore.load()
        settings = loaded
        serverAddress = loaded.serverURL
        connectionMode = loaded.connectionMode
        schoolIdentifier = loaded.schoolIdentifier
        displayName = loaded.displayName
    }

    var roleLabel: String {
        settings.role == .teacher ? "Professor" : "Aluno"
    }

    var isConnected: Bool { connectionState == "connected" }
    var isRegistered: Bool { settings.isRegistered }
    var isInLesson: Bool { activeLesson != nil }
    var isTeacher: Bool { settings.role == .teacher && profile?.isAssigned == true && !settings.isShared }
    var isSharedDevice: Bool { settings.isShared }
    var currentAgentId: UUID? { activeConnectionSettings?.agentId ?? settings.agentId }

    func start() {
        guard refreshTask == nil else { return }
        Task { await telemetry.recordStart() }
        if settings.agentId != nil && !settings.agentToken.isEmpty {
            Task { await connectExisting() }
        }
        refreshTask = Task { [weak self] in
            while !Task.isCancelled {
                try? await Task.sleep(for: .seconds(15))
                await self?.maintainConnection()
            }
        }
    }

    func stop() {
        refreshTask?.cancel()
        refreshTask = nil
        hub?.disconnect()
        hub = nil
        #if os(macOS)
        Task { await screenCapture.stop() }
        blackoutController.setEnabled(false)
        #endif
    }

    func enrollAndConnect() async {
        do {
            activity = "A registar o equipamento…"
            let configured = try ConnectionConfiguration.serverURL(from: serverAddress, mode: connectionMode)
            let normalizedSchoolIdentifier = connectionMode == .cloud
                ? try ConnectionConfiguration.validatedSchoolIdentifier(schoolIdentifier)
                : ""
            let destination: URL
            let certificate: Data?
            if connectionMode == .local {
                let trust = try await bootstrapper.ensureTrusted(
                    configuredURL: configured,
                    authorizationHeaders: ["X-Enrollment-Code": enrollmentCode]
                )
                destination = trust.secureURL
                certificate = trust.rootCertificate
            } else {
                destination = configured
                certificate = nil
            }
            rootCertificate = certificate
            let temporaryAPI = AgentAPIClient(
                baseURL: destination,
                session: makeSession(rootCertificate: certificate),
                settings: nil
            )
            let response = try await temporaryAPI.enroll(
                EnrollmentRequest(
                    machineId: settings.machineId,
                    displayName: displayName.isEmpty ? settings.displayName : displayName,
                    role: .student,
                    classroomId: "PENDENTE",
                    enrollmentCode: connectionMode == .local ? enrollmentCode : "",
                    isShared: false,
                    clientPlatform: currentPlatform().rawValue,
                    schoolIdentifier: connectionMode == .cloud ? normalizedSchoolIdentifier : nil
                )
            )
            settings.serverURL = normalizedServerURL(destination)
            settings.connectionMode = connectionMode
            settings.schoolIdentifier = normalizedSchoolIdentifier
            settings.agentId = response.agentId
            settings.agentToken = response.agentToken
            settings.displayName = displayName
            settings.role = .student
            settings.classroomId = "PENDENTE"
            settings.isShared = false
            settingsStore.save(settings)
            schoolIdentifier = normalizedSchoolIdentifier
            serverAddress = settings.serverURL
            try await connect(using: settings, secureURL: destination, rootCertificate: certificate)
        } catch {
            activity = ""
            alert = AgentAlert(title: "Ligação", message: error.localizedDescription)
            await telemetry.warning(category: "Connection", code: "enrollment_failed", message: "Apple agent enrollment failed.", error: error)
        }
    }

    func connectExisting() async {
        guard settings.isRegistered, !isConnecting else { return }
        isConnecting = true
        defer { isConnecting = false }
        do {
            let connectionSettings = activeConnectionSettings
                ?? settingsStore.broadcastSessionSettings()
                ?? settings
            guard let agentId = connectionSettings.agentId else { throw LocalServerError.notEnrolled }
            activity = "A ligar ao servidor…"
            let configured = try ConnectionConfiguration.serverURL(
                from: connectionSettings.serverURL,
                mode: connectionSettings.connectionMode
            )
            if connectionSettings.connectionMode == .local {
                let trust = try await bootstrapper.ensureTrusted(
                    configuredURL: configured,
                    authorizationHeaders: [
                        "X-Agent-Id": agentId.uuidString,
                        "X-Agent-Token": connectionSettings.agentToken
                    ]
                )
                try await connect(
                    using: connectionSettings,
                    secureURL: trust.secureURL,
                    rootCertificate: trust.rootCertificate
                )
            } else {
                _ = try ConnectionConfiguration.validatedSchoolIdentifier(connectionSettings.schoolIdentifier)
                try await connect(using: connectionSettings, secureURL: configured, rootCertificate: nil)
            }
        } catch {
            connectionState = "error"
            activity = ""
            await telemetry.warning(category: "Connection", code: "server_connection_retry", message: "Connection to the local server will be retried.", error: error)
        }
    }

    func applicationBecameActive() {
        isReplayKitBroadcasting = settingsStore.isBroadcastLikelyActive()
        if isReplayKitBroadcasting {
            broadcastAuthorizationRequested = false
            activity = "Modo aula ativo. Pode utilizar outras aplicações."
        }
        if let pendingBlackout = settingsStore.pendingBlackout() {
            blackout = pendingBlackout
        }
        if let frame = settingsStore.receivedScreenFrame() {
            receivedScreenFrame = frame
            blackout = false
        }
        start()
        guard settings.isRegistered else { return }
        Task { await connectExisting() }
    }

    func applicationEnteredBackground() {
        #if os(iOS)
        if let activeConnectionSettings {
            settingsStore.updateBroadcastSession(activeConnectionSettings)
        }
        hub?.disconnect()
        hub = nil
        connectionState = isReplayKitBroadcasting ? "broadcasting" : "suspended"
        #endif
    }

    func unregisterDevice() async {
        hub?.disconnect()
        hub = nil
        api = nil
        activeConnectionSettings = nil
        activeLesson = nil
        clearLessonDocuments()
        profile = nil
        receivedScreenFrame = nil
        blackout = false
        removeMedia()
        broadcastAuthorizationRequested = false
        isReplayKitBroadcasting = false
        connectionState = "disconnected"
        activity = ""
        #if os(macOS)
        await screenCapture.stop()
        blackoutController.setEnabled(false)
        #endif

        settings = settingsStore.clearRegistration(preserving: settings)
        serverAddress = settings.serverURL
        connectionMode = settings.connectionMode
        schoolIdentifier = ""
        displayName = settings.displayName
        enrollmentCode = ""
        roomCode = ""
        studentName = ""
    }

    func joinSharedRoom() async {
        guard roomCode.count == 6, let api else {
            alert = AgentAlert(title: "Sala", message: "Introduza o código de seis algarismos.")
            return
        }
        do {
            let resolution = try await api.resolveRoom(code: roomCode, studentName: studentName)
            if resolution.isLocal, let lesson = resolution.lesson {
                activeConnectionSettings = settings
                settingsStore.updateBroadcastSession(settings)
                activeLesson = lesson
                activity = "Ligado a \(lesson.roomName)"
                roomCode = ""
                return
            }
            guard let token = resolution.handoffToken else { throw LocalServerError.invalidResponse }
            var lastError: Error = LocalServerError.invalidResponse
            for rawURL in resolution.serverUrls {
                do {
                    guard let destination = URL(string: rawURL) else { continue }
                    let roamingURL: URL
                    let certificate: Data?
                    if settings.connectionMode == .local {
                        let trust = try await bootstrapper.ensureTrusted(
                            configuredURL: destination,
                            authorizationHeaders: ["X-Room-Handoff": token]
                        )
                        roamingURL = trust.secureURL
                        certificate = trust.rootCertificate
                    } else {
                        roamingURL = try ConnectionConfiguration.serverURL(
                            from: destination.absoluteString,
                            mode: .cloud
                        )
                        certificate = nil
                    }
                    let session = makeSession(rootCertificate: certificate)
                    let roamingAPI = AgentAPIClient(baseURL: roamingURL, session: session, settings: nil)
                    let roaming = try await roamingAPI.roam(
                        handoffToken: token,
                        clientPlatform: currentPlatform().rawValue
                    )
                    var roamingSettings = settings
                    roamingSettings.serverURL = roamingURL.absoluteString
                    roamingSettings.agentId = roaming.enrollment.agentId
                    roamingSettings.agentToken = roaming.enrollment.agentToken
                    roamingSettings.role = .student
                    roamingSettings.classroomId = "PARTILHADO"
                    roamingSettings.isShared = true
                    try await connect(
                        using: roamingSettings,
                        secureURL: roamingURL,
                        rootCertificate: certificate
                    )
                    activeLesson = roaming.lesson
                    activity = "Ligado a \(roaming.lesson.roomName)"
                    roomCode = ""
                    return
                } catch {
                    lastError = error
                }
            }
            throw lastError
        } catch {
            alert = AgentAlert(title: "Sala", message: error.localizedDescription)
        }
    }

    func requestTeacherShare() async {
        await startCapture(viewers: [], publishesStudentScreen: false, displayIndex: 0)
    }

    func stopSharing() async {
        #if os(macOS)
        await screenCapture.stop()
        #else
        broadcastAuthorizationRequested = false
        #endif
        try? await hub?.publishStopped(viewers: activeViewers)
        activeViewers = []
        activity = ""
    }

    private func connect(
        using activeSettings: AgentSettings,
        secureURL: URL,
        rootCertificate: Data?
    ) async throws {
        hub?.disconnect()
        self.rootCertificate = rootCertificate
        let session = makeSession(rootCertificate: rootCertificate)
        let client = AgentAPIClient(baseURL: secureURL, session: session, settings: activeSettings)
        let connection = ClassroomHubConnection(baseURL: secureURL, session: session, settings: activeSettings)
        connection.onCommand = { [weak self] command in await self?.handle(command) }
        connection.onScreenFrame = { [weak self] frame in await self?.receive(frame: frame) }
        connection.onScreenStopped = { [weak self] in await self?.stopReceivedScreen() }
        connection.onLessonEnded = { [weak self] lessonId in await self?.lessonEnded(lessonId) }
        connection.onDocumentsChanged = { [weak self] lessonId in
            await self?.documentsChanged(lessonId)
        }
        connection.onStateChanged = { [weak self] state in await self?.setConnectionState(state) }
        try await connection.connect()
        api = client
        hub = connection
        activeConnectionSettings = activeSettings
        #if os(iOS)
        settingsStore.updateBroadcastSession(activeSettings)
        #endif
        connectionState = "connected"
        activity = ""
        try await client.updateCapabilities(
            AgentCapabilitiesRequest(
                displays: currentDisplays(),
                displayName: activeSettings.displayName,
                clientVersion: Bundle.main.infoDictionary?["CFBundleShortVersionString"] as? String ?? "0.1.0",
                clientPlatform: currentPlatform().rawValue,
                capabilities: AgentCapability.allCases.map(\.rawValue)
            )
        )
        await refreshProfile()
        await refreshActiveLesson()
        if activeLesson == nil, activeSettings.agentId != settings.agentId {
            settingsStore.updateBroadcastSession(settings)
            connection.disconnect()
            api = nil
            hub = nil
            activeConnectionSettings = nil
            connectionState = "disconnected"
            throw LocalServerError.disconnected
        }
        await ApplePermissionManager.requestAfterRegistration()
        await telemetry.information(category: "Connection", code: "server_connected", message: "Connected to the classroom server.")
        await telemetry.uploadIfDue(using: client, force: true)
    }

    private func maintainConnection() async {
        guard settings.isRegistered else { return }
        isReplayKitBroadcasting = settingsStore.isBroadcastLikelyActive()
        if isReplayKitBroadcasting {
            broadcastAuthorizationRequested = false
            activity = "Modo aula ativo. Pode utilizar outras aplicações."
        }
        if !isConnected {
            await connectExisting()
        } else {
            await telemetry.recordConnected(seconds: 15)
            await refreshProfile()
            await refreshActiveLesson()
            if let api { await telemetry.uploadIfDue(using: api) }
        }
    }

    private func refreshProfile() async {
        guard let api else { return }
        do {
            let current = try await api.profile()
            profile = current
            guard activeConnectionSettings?.agentId == settings.agentId,
                  activeConnectionSettings?.serverURL == settings.serverURL else { return }
            let changed = settings.displayName != current.displayName ||
                settings.role != current.role ||
                settings.classroomId != current.classroomId ||
                settings.isShared != current.isShared
            if changed {
                settings.displayName = current.displayName
                settings.role = current.role
                settings.classroomId = current.classroomId
                settings.isShared = current.isShared
                displayName = current.displayName
                settingsStore.save(settings)
            }
        } catch {
            // Keep the live hub connection; the next maintenance cycle retries the profile.
        }
    }

    private func refreshActiveLesson() async {
        guard let api else { return }
        do {
            let previousIdentifier = activeLesson?.lessonId
            activeLesson = try await api.activeLesson()
            if activeLesson?.lessonId != previousIdentifier {
                clearLessonDocuments()
                #if os(iOS)
                if activeLesson != nil, !isReplayKitBroadcasting {
                    prepareClassroomMode()
                }
                #endif
            }
            await refreshDocuments()
        } catch {
            // Preserve the last known lesson during a transient outage. SignalR's LessonEnded
            // event and the next successful refresh independently clear stale state.
        }
    }

    private func lessonEnded(_ lessonId: UUID) async {
        guard activeLesson?.lessonId == lessonId else { return }
        activeLesson = nil
        clearLessonDocuments()
        receivedScreenFrame = nil
        blackout = false
        removeMedia()
        await stopSharing()

        settingsStore.clearBackgroundPresentation()
        if activeConnectionSettings?.agentId != settings.agentId ||
            activeConnectionSettings?.serverURL != settings.serverURL {
            api = nil
            hub?.disconnect()
            hub = nil
            activeConnectionSettings = nil
            connectionState = "disconnected"
            try? await Task.sleep(for: .milliseconds(150))
            await connectExisting()
        } else {
            settingsStore.updateBroadcastSession(settings)
        }
    }

    private func handle(_ command: ClassroomCommand) async {
        await telemetry.information(
            category: "Command",
            code: "command_received",
            message: "Received classroom command \(command.kind.rawValue)."
        )
        do {
            switch command.kind {
            case .showMessage:
                alert = AgentAlert(
                    title: "Mensagem do professor",
                    message: command.payload["message"]?.stringValue ?? ""
                )
            case .launchApplication:
                try await PlatformApplicationLauncher.launch(
                    applicationId: command.payload["applicationId"]?.stringValue ?? "",
                    fileName: command.payload["fileName"]?.stringValue,
                    arguments: command.payload["arguments"]?.stringValue
                )
            case .startScreenShare:
                await startCapture(
                    viewers: command.payload["viewerAgentIds"]?.uuidArray ?? [],
                    publishesStudentScreen: false,
                    displayIndex: command.payload["monitorIndex"]?.intValue ?? 0
                )
            case .stopScreenShare:
                await stopSharing()
            case .checkForUpdate:
                alert = AgentAlert(
                    title: "Atualizações",
                    message: "As atualizações Apple são instaladas através da App Store."
                )
            case .startBlackout:
                media = nil
                receivedScreenFrame = nil
                blackout = true
                #if os(macOS)
                blackoutController.setEnabled(true)
                #endif
            case .stopBlackout:
                blackout = false
                #if os(macOS)
                blackoutController.setEnabled(false)
                #endif
            case .startStudentView:
                await startCapture(
                    viewers: command.payload["viewerAgentIds"]?.uuidArray ?? [],
                    publishesStudentScreen: true,
                    displayIndex: command.payload["monitorIndex"]?.intValue ?? 0
                )
            case .stopStudentView:
                await stopSharing()
            case .showMedia:
                guard let api else { throw LocalServerError.disconnected }
                blackout = false
                receivedScreenFrame = nil
                media = try await MediaService(api: api).download(command: command)
            case .stopMedia:
                removeMedia()
            }
        } catch {
            alert = AgentAlert(title: "Comando", message: error.localizedDescription)
        }
    }

    private func startCapture(viewers: [UUID], publishesStudentScreen: Bool, displayIndex: Int) async {
        activeViewers = viewers
        activeCapturePublishesStudentScreen = publishesStudentScreen
        #if os(macOS)
        do {
            try await screenCapture.start(displayIndex: displayIndex) { [weak self] frame in
                guard let self else { return }
                if publishesStudentScreen {
                    try await self.hub?.publishStudentFrame(frame, viewers: viewers)
                } else {
                    try await self.hub?.publishTeacherFrame(frame, viewers: viewers)
                }
            }
            activity = publishesStudentScreen ? "Ecrã do aluno partilhado" : "Ecrã do professor partilhado"
        } catch {
            alert = AgentAlert(title: "Partilha de ecrã", message: error.localizedDescription)
        }
        #else
        settingsStore.prepareBroadcast(
            viewers: viewers,
            publishesStudentScreen: publishesStudentScreen,
            settings: activeConnectionSettings ?? settings
        )
        if settingsStore.isBroadcastLikelyActive() {
            isReplayKitBroadcasting = true
            broadcastAuthorizationRequested = false
            activity = publishesStudentScreen
                ? "Ecrã do aluno partilhado"
                : "Modo aula ativo. Pode utilizar outras aplicações."
            return
        }
        broadcastAuthorizationRequested = true
        alert = AgentAlert(
            title: "Autorizar partilha",
            message: "O iPadOS exige que confirme a partilha no seletor do sistema."
        )
        #endif
    }

    private func receive(frame: Data) {
        guard settings.role == .student else { return }
        blackout = false
        removeMedia()
        receivedScreenFrame = frame
    }

    private func stopReceivedScreen() {
        receivedScreenFrame = nil
    }

    private func setConnectionState(_ value: String) {
        connectionState = value
    }

    func prepareClassroomMode() {
        #if os(iOS)
        if settingsStore.isBroadcastLikelyActive() {
            isReplayKitBroadcasting = true
            broadcastAuthorizationRequested = false
            activity = "Modo aula ativo. Pode utilizar outras aplicações."
            return
        }
        settingsStore.prepareBroadcast(
            viewers: [],
            publishesStudentScreen: false,
            settings: activeConnectionSettings ?? settings
        )
        broadcastAuthorizationRequested = true
        activity = "Confirme «Iniciar transmissão» para manter o agente ligado noutras aplicações."
        #endif
    }

    func downloadDocument(_ document: LessonDocumentSummary) async {
        guard let api, let lessonId = activeLesson?.lessonId else { return }
        do {
            documentActivity = "A transferir \(document.fileName)…"
            let url = try await api.downloadDocument(lessonId: lessonId, document: document)
            downloadedDocuments[document.documentId] = url
            documentActivity = "Ficheiro pronto para guardar ou partilhar."
        } catch {
            documentActivity = ""
            alert = AgentAlert(title: "Ficheiros da aula", message: error.localizedDescription)
        }
    }

    func uploadDocument(_ url: URL) async {
        guard let api, let lessonId = activeLesson?.lessonId else { return }
        let scoped = url.startAccessingSecurityScopedResource()
        defer { if scoped { url.stopAccessingSecurityScopedResource() } }
        do {
            documentActivity = "A enviar \(url.lastPathComponent)…"
            try await api.uploadDocument(lessonId: lessonId, fileURL: url)
            documentActivity = "Ficheiro enviado ao professor."
            await refreshDocuments()
        } catch {
            documentActivity = ""
            alert = AgentAlert(title: "Enviar ficheiro", message: error.localizedDescription)
        }
    }

    private func refreshDocuments() async {
        guard settings.role == .student, let api, let lessonId = activeLesson?.lessonId else {
            lessonDocuments = []
            return
        }
        do {
            lessonDocuments = try await api.lessonDocuments(lessonId: lessonId)
                .filter { !$0.isSubmission }
        } catch {
            // DocumentsChanged and the next maintenance pass retry transient failures.
        }
    }

    private func documentsChanged(_ lessonId: UUID) async {
        guard activeLesson?.lessonId == lessonId else { return }
        await refreshDocuments()
    }

    private func clearLessonDocuments() {
        downloadedDocuments.values.forEach { try? FileManager.default.removeItem(at: $0) }
        downloadedDocuments = [:]
        lessonDocuments = []
        documentActivity = ""
    }

    func removeMedia() {
        if let media { try? FileManager.default.removeItem(at: media.fileURL) }
        media = nil
    }

    private func currentPlatform() -> AgentPlatform {
        #if os(macOS)
        return .macOS
        #else
        return .iPadOS
        #endif
    }

    private func normalizedServerURL(_ url: URL) -> String {
        let value = url.absoluteString
        return value.hasSuffix("/") ? String(value.dropLast()) : value
    }

    private func makeSession(rootCertificate: Data?) -> URLSession {
        guard let rootCertificate else { return URLSession(configuration: .default) }
        return URLSession(
            configuration: .default,
            delegate: PinnedServerTrustDelegate(rootCertificate: rootCertificate),
            delegateQueue: nil
        )
    }

    private func currentDisplays() -> [DisplayDescriptor] {
        #if os(macOS)
        return NSScreen.screens.enumerated().map { index, screen in
            DisplayDescriptor(
                index: index,
                name: screen.localizedName,
                width: Int(screen.frame.width),
                height: Int(screen.frame.height),
                isPrimary: screen == NSScreen.main
            )
        }
        #else
        let bounds = UIScreen.main.nativeBounds
        return [DisplayDescriptor(
            index: 0,
            name: UIDevice.current.model,
            width: Int(bounds.width),
            height: Int(bounds.height),
            isPrimary: true
        )]
        #endif
    }
}
