import ReplayKit
import SwiftUI
import UIKit

struct BroadcastPicker: UIViewRepresentable {
    private static let extensionIdentifier = "app.iwebclassroom.agent.broadcast"

    func makeUIView(context: Context) -> RPSystemBroadcastPickerView {
        let picker = RPSystemBroadcastPickerView(
            frame: CGRect(x: 0, y: 0, width: 64, height: 56)
        )
        configure(picker)
        return picker
    }

    func updateUIView(_ picker: RPSystemBroadcastPickerView, context: Context) {
        configure(picker)
    }

    func sizeThatFits(
        _ proposal: ProposedViewSize,
        uiView: RPSystemBroadcastPickerView,
        context: Context
    ) -> CGSize? {
        CGSize(width: proposal.width ?? 64, height: proposal.height ?? 56)
    }

    private func configure(_ picker: RPSystemBroadcastPickerView) {
        picker.preferredExtension = Self.extensionIdentifier
        picker.showsMicrophoneButton = false
        picker.tintColor = .white
        picker.backgroundColor = UIColor(red: 0.13, green: 0.43, blue: 0.88, alpha: 1)
        picker.layer.cornerRadius = 14
        picker.layer.masksToBounds = true
        picker.accessibilityLabel = "Iniciar transmissão do modo aula"
        picker.accessibilityHint = "Abre a confirmação de transmissão do iPadOS"

        // RPSystemBroadcastPickerView owns the button that is allowed to start a ReplayKit
        // broadcast. Styling that public UIButton keeps the required system action visible;
        // the application must not replace it with a normal SwiftUI button.
        for button in picker.subviews.compactMap({ $0 as? UIButton }) {
            let configuration = UIImage.SymbolConfiguration(pointSize: 24, weight: .semibold)
            button.setImage(UIImage(systemName: "record.circle", withConfiguration: configuration), for: .normal)
            button.tintColor = .white
            button.accessibilityLabel = "Iniciar transmissão"
            button.accessibilityHint = "Confirme Iniciar transmissão no painel do iPadOS"
        }
    }
}
