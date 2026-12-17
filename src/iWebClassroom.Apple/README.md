# iWebClassroom Apple Agent

Native Swift client for iPadOS and macOS. It intentionally uses the same local or iWebIT Cloud server,
enrollment endpoints, agent headers, SignalR hub methods and classroom command payloads as the
existing Windows agent.

## Targets

- iWebClassroom-iPadOS: teacher and student modes in one app.
- iWebClassroom-macOS: teacher and student modes in one app.
- iWebClassroom-Broadcast: ReplayKit upload extension used by iPadOS after explicit user consent.

The role is never a separate build setting. The server profile (role, classroomId, isShared)
decides whether the UI presents the embedded teacher console or the student/shared-device flow.

## Functional parity

- Uses the existing enrollment, profile, capabilities, room roaming, media and telemetry APIs.
- Uses the existing SignalR commands and JPEG screen-frame protocol without a second server.
- Supports server-assigned teacher, student and shared-device modes from the same app binary.
- Receives teacher screens, presents verified media, shows messages and handles blackout commands.
- Publishes teacher or student screens with ScreenCaptureKit on macOS and ReplayKit on iPadOS.
- Embeds the existing teacher web console when the server assigns the device as a teacher.
- Reads the existing active-lesson endpoint, reacts to `LessonEnded` and presents the room,
  teacher, participant and expected end time without introducing another protocol.
- Lists the teacher's lesson documents, downloads them through the authenticated agent endpoint
  and lets students upload submissions through the existing multipart contract. The
  `DocumentsChanged` hub event refreshes the list without polling delays.
- Reconnects automatically and reports the same diagnostic and usage data as the Windows agent.
- Hides connection editing after enrollment. Deregistration is an explicit confirmed action that
  deletes the Keychain token, local trust and saved tenant configuration.

## Generate the Xcode project

The source of truth is project.yml. On a macOS GitHub runner:

    brew install xcodegen
    cd src/iWebClassroom.Apple
    xcodegen generate
    xcodebuild -project iWebClassroom.xcodeproj -scheme iWebClassroom-iPadOS -showBuildSettings
    xcodebuild -project iWebClassroom.xcodeproj -scheme iWebClassroom-macOS -showBuildSettings

No Apple signing secret belongs in this directory. Bundle identifiers and signing values are
provided by the Apple Developer account and GitHub environment at release time.

## GitHub Actions from Windows

- `.github/workflows/apple-build.yml` generates the Xcode project and builds both platforms
  without signing.
- `.github/workflows/apple-release.yml` uses Xcode cloud signing and can export signed artifacts
  or upload both platforms to TestFlight.
- The complete Apple Developer and GitHub setup for a Windows-only workstation is documented in
  `docs/apple/APPLE-GITHUB-WINDOWS.md`.

## Local server trust

The Windows server exposes its public school CA on the bootstrap HTTP port 7080. Apple platforms
cannot install a root certificate
silently. This client stores that CA inside its sandbox and uses it as a private trust anchor for
HTTPS and WebSocket connections to port 7443. TLS validation is never disabled.

## Local and iWebIT Cloud enrollment

The same iPadOS and macOS applications support two explicit connection modes:

- **Local server** accepts the school server address and keeps the existing private-CA bootstrap
  on ports 7080/7443. No NIF is sent.
- **iWebIT Cloud** requires a public HTTPS address and the school's NIF. The NIF is normalized and
  sent as the existing `schoolIdentifier` enrollment field; the Cloud node resolves the tenant,
  enforces the device limit and requires the `agents-macos-ipados` license module.

Profile, capabilities and SignalR/WebSocket traffic use the same enrolled agent identity after
registration. Public Cloud certificates use the Apple system trust store, including connections
through reverse proxies. Local certificates remain pinned to the school CA. Agent tokens are held
in a shared, device-only Keychain item so the ReplayKit extension can authenticate without placing
credentials in the App Group preferences. The NIF is stored only as sandboxed connection
configuration and no password is retained.

## Platform constraints

- macOS uses ScreenCaptureKit and requires Screen Recording permission.
- The macOS coordinator starts with the application, remains alive behind a menu bar item when its
  window closes and uses the App Store-compatible `SMAppService.mainApp` login item API.
- iPadOS uses ReplayKit. The teacher can request capture, but the person using the iPad must start
  the system broadcast explicitly. The dashboard first prepares the classroom credentials and then
  exposes the real `RPSystemBroadcastPickerView` as a high-contrast blue record button. Tapping that
  button opens the protected iPadOS **Start Broadcast** confirmation; explanatory text alone is not
  an authorization control.
- iPadOS does not permit a normal classroom WebSocket to run indefinitely after the app is
  suspended. The dashboard therefore offers a visible **Modo aula** action at the start of each
  lesson. After the required system confirmation, the ReplayKit extension owns an authenticated
  connection, receives classroom commands, sends SignalR heartbeats and reconnects independently
  while another app is foreground. It does not upload frames until the teacher requests them.
  Shared-room handoff credentials are stored in a separate device-only Keychain item and the
  extension switches to that temporary identity without replacing the device registration.
  Teacher-screen and blackout commands received in the extension are persisted and generate an
  immediate notification; the presentation is restored when the main app becomes foreground.
  Without an active broadcast, the main application reconnects and refreshes the lesson when it
  returns, but Apple does not allow an App Store app to promise permanent background presence.
- Notification permission is requested after registration. macOS also requests Screen Recording
  permission at that point and the system remembers the decision. ReplayKit consent on iPadOS is a
  protected system action and must be confirmed by the user for each broadcast session.
- iPadOS blackout covers the iWebClassroom app. A true device-wide lock requires a supervised iPad
  and an MDM App Lock command.
- macOS can open the native TextEdit and Calculator equivalents. iPadOS only opens applications
  that expose an approved URL or Universal Link.
