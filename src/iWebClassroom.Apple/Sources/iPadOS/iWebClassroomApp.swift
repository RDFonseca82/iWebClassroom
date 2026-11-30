import SwiftUI

@main
struct iWebClassroomApp: App {
    @Environment(\.scenePhase) private var scenePhase
    @StateObject private var coordinator = AgentCoordinator()

    var body: some Scene {
        WindowGroup {
            RootView(coordinator: coordinator)
        }
        .onChange(of: scenePhase) { _, phase in
            if phase == .active {
                coordinator.start()
            }
        }
    }
}
