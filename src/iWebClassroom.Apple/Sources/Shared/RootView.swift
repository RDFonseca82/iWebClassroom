import AVKit
import SwiftUI
import UniformTypeIdentifiers

#if os(macOS)
import AppKit
#else
import UIKit
#endif

struct RootView: View {
    @ObservedObject var coordinator: AgentCoordinator
    @State private var confirmsUnregister = false
    @State private var importsStudentDocument = false

    var body: some View {
        ZStack {
            Group {
                if !coordinator.isRegistered {
                    registrationView
                } else if coordinator.isTeacher,
                          let url = URL(string: coordinator.settings.serverURL) {
                    teacherLayout(serverURL: url)
                } else {
                    registeredDashboard
                }
            }

            if let frame = coordinator.receivedScreenFrame {
                ReceivedScreenView(data: frame)
                    .transition(.opacity)
                    .zIndex(20)
            }

            if let media = coordinator.media {
                MediaPresentationView(media: media)
                    .transition(.opacity)
                    .zIndex(30)
            }

            if coordinator.blackout {
                VStack(spacing: 28) {
                    Image("BrandMark")
                        .resizable()
                        .scaledToFit()
                        .frame(width: 150, height: 150)
                        .padding(10)
                        .background(.white, in: RoundedRectangle(cornerRadius: 24))
                    Text("Atenção ao Professor")
                        .font(.largeTitle.bold())
                        .multilineTextAlignment(.center)
                        .foregroundStyle(.white)
                }
                .frame(maxWidth: .infinity, maxHeight: .infinity)
                .padding(32)
                .background(BrandPalette.navy)
                .ignoresSafeArea()
                .zIndex(40)
            }
        }
        .background(BrandPalette.canvas.ignoresSafeArea())
        .preferredColorScheme(.light)
        .alert(item: $coordinator.alert) { alert in
            Alert(title: Text(alert.title), message: Text(alert.message), dismissButton: .default(Text("OK")))
        }
        .confirmationDialog(
            "Desregistar este dispositivo?",
            isPresented: $confirmsUnregister,
            titleVisibility: .visible
        ) {
            Button("Desregistar este dispositivo", role: .destructive) {
                Task { await coordinator.unregisterDevice() }
            }
            Button("Cancelar", role: .cancel) {}
        } message: {
            Text("A ligação, o identificador e as credenciais guardadas no Keychain serão removidos. O dispositivo terá de ser registado novamente para voltar a entrar nas aulas.")
        }
        .task { coordinator.start() }
        .fileImporter(
            isPresented: $importsStudentDocument,
            allowedContentTypes: [.item],
            allowsMultipleSelection: false
        ) { result in
            guard case .success(let urls) = result, let url = urls.first else { return }
            Task { await coordinator.uploadDocument(url) }
        }
    }

    private var registrationView: some View {
        NavigationStack {
            Form {
                Section {
                    HStack(spacing: 14) {
                        Image("BrandMark")
                            .resizable()
                            .scaledToFit()
                            .frame(width: 58, height: 58)
                            .clipShape(RoundedRectangle(cornerRadius: 13))
                        VStack(alignment: .leading, spacing: 3) {
                            Text("iWebClassroom")
                                .font(.title2.bold())
                                .foregroundStyle(BrandPalette.navy)
                            Text(platformAgentTitle)
                                .font(.caption.weight(.semibold))
                                .foregroundStyle(BrandPalette.blue)
                        }
                    }
                    .padding(.vertical, 6)
                }

                Section("Servidor") {
                    Picker("Tipo de servidor", selection: $coordinator.connectionMode) {
                        ForEach(ServerConnectionMode.allCases, id: \.self) { mode in
                            Text(mode.title).tag(mode)
                        }
                    }
                    .pickerStyle(.segmented)

                    TextField("Endereço do servidor", text: $coordinator.serverAddress)
                        .textContentType(.URL)
                        .textFieldStyle(.roundedBorder)

                    if coordinator.connectionMode == .cloud {
                        TextField("NIF da escola", text: $coordinator.schoolIdentifier)
                            .textFieldStyle(.roundedBorder)
                            #if os(iOS)
                            .textInputAutocapitalization(.characters)
                            .autocorrectionDisabled()
                            .keyboardType(.asciiCapable)
                            #endif
                        Text("A iWebIT Cloud exige HTTPS público e associa o equipamento à escola indicada.")
                            .font(.caption)
                            .foregroundStyle(.secondary)
                    }

                    TextField("Nome do equipamento", text: $coordinator.displayName)
                        .textFieldStyle(.roundedBorder)
                    if coordinator.connectionMode == .local {
                        SecureField("Código de registo (se aplicável)", text: $coordinator.enrollmentCode)
                            .textFieldStyle(.roundedBorder)
                    }
                }

                Section {
                    Button("Registar e ligar") {
                        Task { await coordinator.enrollAndConnect() }
                    }
                    .buttonStyle(.borderedProminent)
                    .tint(BrandPalette.blue)

                    if !coordinator.activity.isEmpty {
                        Label(coordinator.activity, systemImage: "arrow.triangle.2.circlepath")
                            .foregroundStyle(.secondary)
                    }
                }
            }
            .navigationTitle("Configurar agente")
        }
    }

    private var registeredDashboard: some View {
        NavigationStack {
            ScrollView {
                VStack(spacing: 18) {
                    dashboardHeader

                    if let lesson = coordinator.activeLesson {
                        lessonCard(lesson)
                        if coordinator.settings.role == .student {
                            documentsCard
                        }
                    } else {
                        waitingCard
                    }

                    if coordinator.isSharedDevice && coordinator.activeLesson == nil {
                        sharedRoomCard
                    }

                    connectionCard

                    #if os(iOS)
                    replayKitCard
                    #endif

                    unregisterButton
                }
                .padding(24)
                .frame(maxWidth: 920)
                .frame(maxWidth: .infinity)
            }
            .background(BrandPalette.canvas)
            .navigationTitle("iWebClassroom")
        }
    }

    private var dashboardHeader: some View {
        HStack(spacing: 14) {
            Image("BrandMark")
                .resizable()
                .scaledToFit()
                .frame(width: 58, height: 58)
                .clipShape(RoundedRectangle(cornerRadius: 13))
            VStack(alignment: .leading, spacing: 3) {
                Text("iWebClassroom")
                    .font(.title2.bold())
                    .foregroundStyle(.white)
                Text(platformAgentTitle.uppercased())
                    .font(.caption2.weight(.bold))
                    .tracking(1.7)
                    .foregroundStyle(BrandPalette.mint)
            }
            Spacer()
            statusBadge
        }
        .padding(20)
        .background(
            LinearGradient(
                colors: [BrandPalette.navy, BrandPalette.navy.opacity(0.94)],
                startPoint: .leading,
                endPoint: .trailing
            ),
            in: RoundedRectangle(cornerRadius: 20)
        )
    }

    private func lessonCard(_ lesson: LessonSessionSummary) -> some View {
        VStack(alignment: .leading, spacing: 18) {
            HStack {
                VStack(alignment: .leading, spacing: 5) {
                    Text("AULA ATIVA")
                        .font(.caption.weight(.bold))
                        .tracking(1.4)
                        .foregroundStyle(BrandPalette.blue)
                    Text("Em aula")
                        .font(.largeTitle.bold())
                        .foregroundStyle(BrandPalette.navy)
                }
                Spacer()
                Label(
                    coordinator.isConnected ? "Ligado à aula" : "A restabelecer ligação…",
                    systemImage: coordinator.isConnected ? "checkmark.circle.fill" : "arrow.triangle.2.circlepath"
                )
                .font(.subheadline.weight(.semibold))
                .foregroundStyle(coordinator.isConnected ? BrandPalette.green : .orange)
            }

            Divider()

            Grid(alignment: .leading, horizontalSpacing: 18, verticalSpacing: 11) {
                lessonRow("Aula / sala", value: lesson.roomName)
                lessonRow("Professor", value: lesson.teacherDisplayName)
                if let email = lesson.teacherEmail, !email.isEmpty {
                    lessonRow("E-mail", value: email)
                }
                lessonRow("Turma / atribuição", value: coordinator.settings.classroomId)
                if let participant = participantName(in: lesson), !participant.isEmpty {
                    lessonRow("Aluno", value: participant)
                }
                if let code = lesson.joinCode, !code.isEmpty {
                    lessonRow("Código da sala", value: code)
                }
                lessonRow("Termina", value: formattedDate(lesson.expiresAtUtc))
            }

            #if os(iOS)
            if coordinator.broadcastAuthorizationRequested {
                Divider()
                HStack(spacing: 14) {
                    BroadcastPicker()
                        .frame(width: 52, height: 52)
                    VStack(alignment: .leading, spacing: 3) {
                        Text("Autorizar partilha de ecrã")
                            .font(.headline)
                        Text("Confirme «Iniciar transmissão» no seletor do iPadOS.")
                            .font(.caption)
                            .foregroundStyle(.secondary)
                    }
                    Spacer()
                    Button("Cancelar") { Task { await coordinator.stopSharing() } }
                }
            }
            #endif
        }
        .cardStyle(border: BrandPalette.blue.opacity(0.28))
    }

    private var documentsCard: some View {
        VStack(alignment: .leading, spacing: 14) {
            HStack {
                Label("Ficheiros da aula", systemImage: "folder.fill")
                    .font(.title3.bold())
                    .foregroundStyle(BrandPalette.navy)
                Spacer()
                Button {
                    importsStudentDocument = true
                } label: {
                    Label("Enviar ao professor", systemImage: "square.and.arrow.up")
                }
                .buttonStyle(.borderedProminent)
                .tint(BrandPalette.blue)
            }

            Text("Receba as fichas disponibilizadas pelo professor e entregue os seus trabalhos.")
                .font(.callout)
                .foregroundStyle(.secondary)

            if coordinator.lessonDocuments.isEmpty {
                Text("O professor ainda não disponibilizou ficheiros.")
                    .font(.callout)
                    .foregroundStyle(.secondary)
                    .padding(.vertical, 4)
            } else {
                ForEach(coordinator.lessonDocuments) { document in
                    Divider()
                    HStack(spacing: 12) {
                        Image(systemName: "doc.fill")
                            .foregroundStyle(BrandPalette.blue)
                        VStack(alignment: .leading, spacing: 2) {
                            Text(document.fileName)
                                .font(.body.weight(.semibold))
                                .foregroundStyle(BrandPalette.navy)
                            Text(ByteCountFormatter.string(fromByteCount: document.fileSize, countStyle: .file))
                                .font(.caption)
                                .foregroundStyle(.secondary)
                        }
                        Spacer()
                        if let url = coordinator.downloadedDocuments[document.documentId] {
                            ShareLink(item: url) {
                                Label("Guardar", systemImage: "square.and.arrow.down")
                            }
                            .buttonStyle(.bordered)
                        } else {
                            Button {
                                Task { await coordinator.downloadDocument(document) }
                            } label: {
                                Label("Transferir", systemImage: "arrow.down.circle")
                            }
                            .buttonStyle(.bordered)
                        }
                    }
                }
            }

            if !coordinator.documentActivity.isEmpty {
                Label(coordinator.documentActivity, systemImage: "arrow.triangle.2.circlepath")
                    .font(.caption)
                    .foregroundStyle(BrandPalette.blue)
            }
        }
        .frame(maxWidth: .infinity, alignment: .leading)
        .cardStyle(border: BrandPalette.green.opacity(0.28))
    }

    private var waitingCard: some View {
        VStack(alignment: .leading, spacing: 12) {
            Label("Agente preparado", systemImage: "person.crop.circle.badge.checkmark")
                .font(.title3.bold())
                .foregroundStyle(BrandPalette.navy)
            Text("Este dispositivo está registado e fica disponível para as aulas atribuídas pela escola.")
                .foregroundStyle(.secondary)
            if !coordinator.activity.isEmpty {
                Text(coordinator.activity)
                    .font(.callout)
                    .foregroundStyle(BrandPalette.blue)
            }
        }
        .frame(maxWidth: .infinity, alignment: .leading)
        .cardStyle()
    }

    private var connectionCard: some View {
        VStack(alignment: .leading, spacing: 13) {
            Text("Dispositivo")
                .font(.headline)
                .foregroundStyle(BrandPalette.navy)
            LabeledContent("Equipamento", value: coordinator.settings.displayName)
            LabeledContent("Perfil", value: coordinator.roleLabel)
            LabeledContent("Sala atribuída", value: coordinator.settings.classroomId)
            LabeledContent("Ligação", value: coordinator.settings.connectionMode.title)
            LabeledContent("Servidor", value: coordinator.settings.serverURL)
            LabeledContent("Estado", value: connectionStatusText)
            if !coordinator.isConnected {
                Button("Reconectar agora") {
                    Task { await coordinator.connectExisting() }
                }
                .buttonStyle(.borderedProminent)
                .tint(BrandPalette.blue)
            }
        }
        .cardStyle()
    }

    private var sharedRoomCard: some View {
        VStack(alignment: .leading, spacing: 12) {
            Text("Entrar numa sala")
                .font(.headline)
                .foregroundStyle(BrandPalette.navy)
            TextField("Nome do aluno", text: $coordinator.studentName)
            TextField("Código de seis algarismos", text: $coordinator.roomCode)
            Button("Entrar") { Task { await coordinator.joinSharedRoom() } }
                .buttonStyle(.borderedProminent)
                .tint(BrandPalette.blue)
        }
        .cardStyle()
    }

    #if os(iOS)
    private var replayKitCard: some View {
        VStack(alignment: .leading, spacing: 10) {
            Label(
                coordinator.isReplayKitBroadcasting ? "ReplayKit ativo" : "Funcionamento noutras aplicações",
                systemImage: coordinator.isReplayKitBroadcasting ? "record.circle.fill" : "ipad.and.arrow.forward"
            )
            .font(.headline)
            .foregroundStyle(coordinator.isReplayKitBroadcasting ? .red : BrandPalette.navy)
            Text(
                coordinator.isReplayKitBroadcasting
                    ? "A extensão de transmissão mantém a ligação e a partilha enquanto utiliza outra aplicação."
                    : "O iPadOS suspende aplicações normais em segundo plano. Para a partilha continuar noutra aplicação, inicie a transmissão ReplayKit quando o professor a solicitar."
            )
            .font(.callout)
            .foregroundStyle(.secondary)

            if !coordinator.isReplayKitBroadcasting {
                Button("Preparar modo aula") {
                    coordinator.prepareClassroomMode()
                }
                .buttonStyle(.borderedProminent)
                .tint(BrandPalette.blue)

                if coordinator.broadcastAuthorizationRequested {
                    HStack(spacing: 14) {
                        BroadcastPicker()
                            .frame(width: 52, height: 52)
                        VStack(alignment: .leading, spacing: 3) {
                            Text("Toque no botão e escolha «Iniciar transmissão»")
                                .font(.subheadline.weight(.semibold))
                                .foregroundStyle(BrandPalette.navy)
                            Text("É necessária uma confirmação do iPadOS por aula. Depois pode usar qualquer aplicação.")
                                .font(.caption)
                                .foregroundStyle(.secondary)
                        }
                    }
                }
            }
        }
        .cardStyle()
    }
    #endif

    private func teacherLayout(serverURL: URL) -> some View {
        HStack(spacing: 0) {
            VStack(alignment: .leading, spacing: 18) {
                HStack(spacing: 10) {
                    Image("BrandMark")
                        .resizable()
                        .scaledToFit()
                        .frame(width: 45, height: 45)
                        .clipShape(RoundedRectangle(cornerRadius: 10))
                    VStack(alignment: .leading, spacing: 2) {
                        Text("iWebClassroom").font(.headline).foregroundStyle(.white)
                        Text(platformAgentTitle.uppercased())
                            .font(.caption2.weight(.bold))
                            .foregroundStyle(BrandPalette.mint)
                    }
                }

                statusBadge

                if let lesson = coordinator.activeLesson {
                    VStack(alignment: .leading, spacing: 6) {
                        Text("EM AULA")
                            .font(.caption2.bold())
                            .tracking(1.3)
                            .foregroundStyle(BrandPalette.mint)
                        Text(lesson.roomName)
                            .font(.title3.bold())
                            .foregroundStyle(.white)
                        Text(lesson.teacherDisplayName)
                            .font(.caption)
                            .foregroundStyle(.white.opacity(0.72))
                    }
                    .padding(13)
                    .frame(maxWidth: .infinity, alignment: .leading)
                    .background(Color.white.opacity(0.08), in: RoundedRectangle(cornerRadius: 14))
                }

                Button("Partilhar ecrã") {
                    Task { await coordinator.requestTeacherShare() }
                }
                .buttonStyle(.borderedProminent)
                .tint(BrandPalette.blue)

                Button("Parar partilha") {
                    Task { await coordinator.stopSharing() }
                }
                .buttonStyle(.bordered)
                .tint(.white)

                #if os(iOS)
                if coordinator.broadcastAuthorizationRequested {
                    Text("Confirme a transmissão")
                        .font(.caption)
                        .foregroundStyle(.white.opacity(0.75))
                    BroadcastPicker().frame(width: 52, height: 52)
                }
                #endif

                Spacer()
                Button("Desregistar este dispositivo", role: .destructive) {
                    confirmsUnregister = true
                }
                .font(.caption)
            }
            .padding(20)
            .frame(width: 245)
            .background(BrandPalette.navy)

            TeacherConsoleView(serverURL: serverURL, rootCertificate: coordinator.rootCertificate)
        }
    }

    private var unregisterButton: some View {
        Button("Desregistar este dispositivo", role: .destructive) {
            confirmsUnregister = true
        }
        .buttonStyle(.bordered)
        .frame(maxWidth: .infinity, alignment: .trailing)
    }

    private var statusBadge: some View {
        Label(
            connectionStatusText,
            systemImage: coordinator.isConnected ? "checkmark.circle.fill" : "wifi.slash"
        )
        .font(.subheadline.weight(.semibold))
        .foregroundStyle(coordinator.isConnected ? BrandPalette.mint : .secondary)
    }

    private var connectionStatusText: String {
        switch coordinator.connectionState {
        case "connected": return "Ligado"
        case "broadcasting": return "ReplayKit ativo"
        case "suspended": return "Em segundo plano"
        case "error": return "A reconectar"
        default: return "Desligado"
        }
    }

    private var platformAgentTitle: String {
        #if os(macOS)
        return "Agente macOS"
        #else
        return "Agente iPadOS"
        #endif
    }

    private func participantName(in lesson: LessonSessionSummary) -> String? {
        guard let agentId = coordinator.currentAgentId else { return nil }
        return lesson.participants.first(where: { $0.agentId == agentId })?.studentName
    }

    private func formattedDate(_ value: String) -> String {
        let formatter = ISO8601DateFormatter()
        formatter.formatOptions = [.withInternetDateTime, .withFractionalSeconds]
        let date = formatter.date(from: value) ?? ISO8601DateFormatter().date(from: value)
        guard let date else { return value }
        return date.formatted(date: .abbreviated, time: .shortened)
    }

    private func lessonRow(_ title: String, value: String) -> some View {
        GridRow {
            Text(title)
                .font(.caption.weight(.semibold))
                .foregroundStyle(.secondary)
            Text(value)
                .font(.body.weight(.semibold))
                .foregroundStyle(BrandPalette.navy)
        }
    }
}

private enum BrandPalette {
    static let navy = Color(red: 0.02, green: 0.09, blue: 0.18)
    static let blue = Color(red: 0.13, green: 0.43, blue: 0.88)
    static let green = Color(red: 0.08, green: 0.58, blue: 0.43)
    static let mint = Color(red: 0.38, green: 0.91, blue: 0.73)
    static let canvas = Color(red: 0.96, green: 0.97, blue: 0.99)
}

private extension View {
    func cardStyle(border: Color = Color.secondary.opacity(0.16)) -> some View {
        padding(20)
            .background(Color.white, in: RoundedRectangle(cornerRadius: 18))
            .overlay(RoundedRectangle(cornerRadius: 18).stroke(border, lineWidth: 1))
    }
}

private struct ReceivedScreenView: View {
    let data: Data
    var body: some View {
        ZStack {
            Color.black.ignoresSafeArea()
            #if os(macOS)
            if let image = NSImage(data: data) {
                Image(nsImage: image).resizable().scaledToFit()
            }
            #else
            if let image = UIImage(data: data) {
                Image(uiImage: image).resizable().scaledToFit()
            }
            #endif
        }
    }
}

private struct MediaPresentationView: View {
    let media: MediaPresentation
    @State private var player: AVPlayer

    init(media: MediaPresentation) {
        self.media = media
        _player = State(initialValue: AVPlayer(url: media.fileURL))
    }

    var body: some View {
        ZStack {
            Color.black.ignoresSafeArea()
            if media.contentType.hasPrefix("image/") {
                #if os(macOS)
                if let image = NSImage(contentsOf: media.fileURL) {
                    Image(nsImage: image).resizable().scaledToFit()
                }
                #else
                if let image = UIImage(contentsOfFile: media.fileURL.path) {
                    Image(uiImage: image).resizable().scaledToFit()
                }
                #endif
            } else {
                VideoPlayer(player: player)
                    .onAppear { player.play() }
                    .onDisappear { player.pause() }
            }
        }
    }
}
