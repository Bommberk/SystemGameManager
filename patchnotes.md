# 🛠 Architecture Refactoring & Core Updates

- **Namespace Cleanup:** Removed the legacy `Krassheiten.` prefix from all namespaces globally, streamlining project structure to standard scopes like `SystemGameManager.*`.
- **Module Restructuring:** Moved core functionality (`Database`, `PC Info`, `Games`, `Audio`) into dedicated modules within a `/modules/` directory. The database configuration has also been relocated from the root to `/modules/database/systemgamemanager.db`.
- **View Separation:** Decoupled UI logic by encapsulating the primary application window in the new `/view/MainForm.cs`. This separation allows for cleaner service layer interactions.
- **Dependency Updates:** Upgraded critical packages to ensure stability and feature compatibility:
  - `NAudio` updated from `3.3.0` to `3.4.0`.
  - `System.Management` updated from `10.0.5` to `11.0.1`.
  - `Velopack` updated to `1.2.161` for improved packaging support.
- **WebView2 Cleanup:** Added a custom MSBuild target (`RemoveUnusedWebView2WpfReference`) to automatically remove unused WPF WebView references during the build process, reducing binary bloat.

### 🎨 Visual & UX Improvements

- **Theming Engine Implementation:** Introduced `ColorThemes` and `ViewService` to automatically detect system-wide Dark/Light mode settings via the Windows Registry and apply them instantly.
  - Added dynamic helper functions to lighten/darken colors based on the active theme.
- **Custom Themed Controls:** Replaced hardcoded hex values with logic-driven controls:
  - **ThemedTabControl:** Tab pages now automatically respect global theme colors.
  - **Dynamic Button States:** Implemented hover and press effects via helper methods rather than static definitions.
- **Layout Redesign:** Restructured the main window layout into a modern side-bar design with consistent rounded corners aligned to the new global color themes.
- **CSS Refinement:** Fixed CSS selectors in `gamemanager.css` (e.g., changing `.section-headline` to `.section-title`) and limited launcher icon rendering to `max-width: 35px` for better UI consistency.
- **Iconography:** Added Font Awesome SVG icons (`grip`, `bars`, `circle-info`) to the `assets/icons/` directory.

### 🎚 Configuration & Environment

- **Environment State Shift:** Updated the application state from `beta.1` (stable) to **`dev`**.
  - The app window title now explicitly displays "vX.X beta.Y" when in development mode, ensuring transparency for users running preview builds.
- **Config Adjustments:**
  - Renamed `State` variable context in `global-config.cs` and introduced `BetaVersion` tracking.
  - Updated paths for EA Desktop integration.
  - **Removed** the static JSON file `knownLaunchersWithPath.json`, likely migrating launcher detection logic to runtime or configuration-driven discovery within the new module structure.

### 🧹 Audio & Speech Detection Overhaul

- **API Migration (NAudio):** Completed a significant internal migration from legacy `WasapiCapture`/`WasapiLoopbackCapture` to the modern **`WasapiRecorder`** API (introduced in NAudio 3.x).
  - Refactored audio event handlers to accept `ReadOnlySpan<byte>` buffers directly, improving performance.
  - Updated the recording stop logic to handle finalization of `.wav` files correctly using the new builder pattern.
- **Service Integration:** Ensured the `SpeechDetectionService` seamlessly integrates with the new recorder format, processing audio blocks efficiently for features like "Audio-Monitoring".
- **Bug Fix:** Resolved encoding issues in startup console messages (e.g., "Audio-Monitoring läuft..." now displays correctly).

### 🔧 Technical Fixes & Error Handling

- **Robust JSON Parsing:** Enhanced `WebApiHandler` with stricter deserialization logic:
  - Throws explicit `JsonException` if game payloads or lists are null, preventing silent failures or default empty arrays.
  - Improved error messages for unknown API actions before falling back to the error handler.
- **Cleanup:** Removed unused controllers (specifically `PcInfoController` and `GameAudioController`) from debug builds to reduce overhead during initial info loading.
- **Asset Management:** Deprecated static asset files in favor of dynamic path resolution where applicable.

### ⚠ Known Issues & Requirements

- **System Requirements:** Requires Windows 10 or newer due to NAudio 3.x and WebView2 dependencies.
- **Release Type:** Major version bump (`v1.0.0`) indicating a fresh start with breaking internal changes but aiming for a stable foundation moving forward from the `dev` state.