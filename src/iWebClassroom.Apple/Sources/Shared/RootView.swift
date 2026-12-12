import AVKit
import SwiftUI

#if os(macOS)
import AppKit
#else
import UIKit
#endif

struct RootView: View {
    @ObservedObject var coordinator: AgentCoordinator

    var body: some View {
        ZStack {
            Group {
                if coordinator.isTeacher,
                   let url = URL(string: coordinator.settings.serverURL) {
                    teacherLayout(serverURL: url)
                } else {
                    agentLayout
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
                Color.black.ignoresSafeArea().zIndex(40)
            }
        }
        .alert(item: $coordinator.alert) { alert in
            Alert(title: Text(alert.title), message: Text(alert.message), dismissButton: .default(Text("OK")))
        }
        .task { coordinator.start() }
    }

    private func teacherLayout(serverURL: URL) -> some View {
        HStack(spacing: 0) {
            VStack(spacing: 16) {
                Image(systemName: "graduationcap.fill")
                    .font(.system(size: 34))
                    .foregroundStyle(.blue)
                statusBadge
                Button("Partilhar ecrã") {
                    Task { await coordinator.requestTeacherShare() }
                }
                .buttonStyle(.borderedProminent)
                Button("Parar partilha") {
                    Task { await coordinator.stopSharing() }
                }
                .buttonStyle(.bordered)
                #if os(iOS)
                if coordinator.broadcastAuthorizationRequested {
                    Text("Confirme a transmissão")
                        .font(.caption)
                        .multilineTextAlignment(.center)
                    BroadcastPicker()
                        .frame(width: 52, height: 52)
                }
                #endif
                Spacer()
            }
            .padding()
            .frame(width: 160)
            .background(.thinMaterial)
            TeacherConsoleView(serverURL: serverURL, rootCertificate: coordinator.rootCertificate)
        }
    }

    private var agentLayout: some View {
        NavigationStack {
            Form {
                Section("Ligação") {
                    Picker("Tipo de servidor", selection: $coordinator.connectionMode) {
                        ForEach(ServerConnectionMode.allCases, id: \.self) { mode in
                            Text(mode.title).tag(mode)
                        }
                    }
                    .pickerStyle(.segmented)
                    TextField("Servidor", text: $coordinator.serverAddress)
                        .textContentType(.URL)
                    if coordinator.connectionMode == .cloud {
                        TextField("NIF da escola", text: $coordinator.schoolIdentifier)
                            #if os(iOS)
                            .textInputAutocapitalization(.characters)
                            .autocorrectionDisabled()
                            .keyboardType(.asciiCapable)
                            #endif
                        Text("A Cloud usa HTTPS público e associa o equipamento à escola indicada.")
                            .font(.caption)
                            .foregroundStyle(.secondary)
                    }
                    TextField("Nome do equipamento", text: $coordinator.displayName)
                    if coordinator.connectionMode == .local {
                        SecureField("Código de registo (se aplicável)", text: $coordinator.enrollmentCode)
                    }
                    if coordinator.settings.agentId == nil {
                        Button("Registar e ligar") {
                            Task { await coordinator.enrollAndConnect() }
                        }
                        .buttonStyle(.borderedProminent)
                    } else {
                        Button("Voltar a ligar") {
                            Task { await coordinator.connectExisting() }
                        }
                        .buttonStyle(.borderedProminent)
                        Button("Registar novamente") {
                            Task { await coordinator.enrollAndConnect() }
                        }
                        .buttonStyle(.bordered)
                    }
                    statusBadge
                }

                if coordinator.isSharedDevice {
                    Section("Entrar numa sala") {
                        TextField("Nome do aluno", text: $coordinator.studentName)
                        TextField("Código de seis algarismos", text: $coordinator.roomCode)
                        Button("Entrar") { Task { await coordinator.joinSharedRoom() } }
                            .buttonStyle(.borderedProminent)
                    }
                }

                Section("Atribuição") {
                    LabeledContent("Modo", value: coordinator.roleLabel)
                    LabeledContent("Sala", value: coordinator.settings.classroomId)
                    LabeledContent(
                        "Equipamento",
                        value: coordinator.settings.isShared ? "Partilhado" : "Fixo"
                    )
                }

                #if os(iOS)
                if coordinator.broadcastAuthorizationRequested {
                    Section("Partilha de ecrã") {
                        Text("Toque no botão abaixo e confirme Iniciar transmissão.")
                        BroadcastPicker()
                            .frame(width: 52, height: 52)
                        Button("Cancelar") {
                            Task { await coordinator.stopSharing() }
                        }
                    }
                }
                #endif

                if !coordinator.activity.isEmpty {
                    Section("Atividade") { Text(coordinator.activity) }
                }
            }
            .navigationTitle("iWebClassroom")
        }
    }

    private var statusBadge: some View {
        Label(
            coordinator.isConnected ? "Ligado" : "Desligado",
            systemImage: coordinator.isConnected ? "checkmark.circle.fill" : "wifi.slash"
        )
        .foregroundStyle(coordinator.isConnected ? .green : .secondary)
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
