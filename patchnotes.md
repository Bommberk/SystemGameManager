# System & Game Manager – Changelog

### 🔧 Core Logic & Concurrency Safety
- **Game Operation Locking:** Introduced a `SemaphoreSlim` in `WebApiHandler` to serialize operations involving game scanning and library management (`scanGames`, `getGames`, `setGames`, etc.), preventing race conditions during concurrent updates.
- **Robust Scan Handler:** Added dedicated error handling for the `ScanGames` workflow, ensuring that failures (e.g., missing drives) are logged safely without crashing the WebView2 host process.
- **Service Optimization:** Refactored `GameService` to pass game arrays explicitly to setting/application methods (`ApplySavedSettings`, `SetGamesImage`) and improved lookup logic using ordinal string comparison for better performance.

### 🎨 UI/UX Enhancements
- **Refresh Mechanism:** Added a new refresh icon next to game/launcher counts allowing users to manually re-scan the library without restarting the app.
- **Scanning Feedback:** Implemented visual cues during scans:
  - Disabled the scan button to prevent duplicate triggers.
  - Spinning animation for the refresh icon while processing.
  - Clear status text ("Suche läuft...") and a reload action upon success or a user-friendly alert on failure.
- **Audio Device UI:** Improved the audio device selector logic to dynamically populate options and correctly restore the previously selected device index when devices are refreshed.

### 📦 Dependencies & Config Updates
- **NuGet Upgrades:** Updated critical dependencies:
  - `Microsoft.Web.WebView2`: v1.0.4129.50 → v1.0.4402.50
  - `Microsoft.Data.Sqlite`: v10.0.5 → v11.0.1
  - `Svg`: v3.4.7 → v3.4.8
- **Environment State:** Updated application state from `beta.2` to `dev` in configuration files.

### ⚠️ Known Issues & Warnings
- **Drive Unavailability Warning:** Scanning while a game drive is unavailable may inadvertently remove settings for games residing on that drive. Please ensure drives are connected before refreshing the library.

### 🧹 Code Hygiene
- Removed redundant process-saving logic in `GetGameProcess`.
- Streamlined namespace imports and consolidated static usings across handlers.