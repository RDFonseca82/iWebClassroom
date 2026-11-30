import AppKit
import SwiftUI

@main
struct iWebClassroomMacApp: App {
    @StateObject private var coordinator = AgentCoordinator()

    var body: some Scene {
        WindowGroup {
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

        MenuBarExtra("iWebClassroom", systemImage: coordinator.isConnected ? "graduationcap.fill" : "graduationcap") {
            VStack(alignment: .leading, spacing: 10) {
                Text(coordinator.roleLabel)
                    .font(.headline)
                Text(coordinator.isConnected ? "Ligado ao servidor" : "Sem ligação")
                if !coordinator.activity.isEmpty {
                    Text(coordinator.activity)
                        .font(.caption)
                }
                Divider()
                Button("Abrir iWebClassroom") {
                    NSApplication.shared.activate(ignoringOtherApps: true)
                }
                Button("Sair") {
                    coordinator.stop()
                    NSApplication.shared.terminate(nil)
                }
            }
            .padding()
        }
    }
}
