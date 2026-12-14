import AppKit
import SwiftUI

@main
struct iWebClassroomMacApp: App {
    @NSApplicationDelegateAdaptor(MacAppDelegate.self) private var appDelegate
    @StateObject private var coordinator: AgentCoordinator

    init() {
        let coordinator = AgentCoordinator()
        _coordinator = StateObject(wrappedValue: coordinator)
        Task { @MainActor in
            coordinator.start()
            MacBackgroundAgent.enableLaunchAtLogin()
        }
    }

    var body: some Scene {
        WindowGroup(id: "main") {
            RootView(coordinator: coordinator)
                .frame(minWidth: 760, minHeight: 520)
        }
        .commands {
            CommandGroup(replacing: .appTermination) {
                Button("Sair do iWebClassroom") {
                    coordinator.stop()
                    NSApplication.shared.terminate(nil)
                }
                .keyboardShortcut("q")
            }
        }

        MenuBarExtra("iWebClassroom", image: "BrandMark") {
            MacMenuBarView(coordinator: coordinator)
        }
    }
}

private struct MacMenuBarView: View {
    @ObservedObject var coordinator: AgentCoordinator
    @Environment(\.openWindow) private var openWindow

    var body: some View {
        VStack(alignment: .leading, spacing: 10) {
            Text(coordinator.activeLesson == nil ? coordinator.roleLabel : "Em aula")
                .font(.headline)
            if let lesson = coordinator.activeLesson {
                Text(lesson.roomName)
                Text(lesson.teacherDisplayName)
                    .font(.caption)
                    .foregroundStyle(.secondary)
            }
            Label(
                coordinator.isConnected ? "Ligado ao servidor" : "A restabelecer ligação",
                systemImage: coordinator.isConnected ? "checkmark.circle.fill" : "wifi.slash"
            )
            if !coordinator.activity.isEmpty {
                Text(coordinator.activity)
                    .font(.caption)
            }
            Divider()
            Button("Abrir iWebClassroom") {
                openWindow(id: "main")
                NSApplication.shared.activate(ignoringOtherApps: true)
            }
            Button("Sair") {
                coordinator.stop()
                NSApplication.shared.terminate(nil)
            }
        }
        .padding()
        .task { coordinator.start() }
    }
}
