# System & Game Manager – Changelog

### 🛠 Architecture Refactoring
- **Startup Flow Restructuring:** Consolidated `Program.cs` logic into a dedicated `StartApplication` method. Improved the startup sequence to gracefully handle updates and smart home telemetry concurrently.
- **Configuration Update:** Changed default environment state from `stable` to `dev` in `global-config.cs`.

### 🎨 Visual & UX Improvements
- **Custom Application Icon:** Replaced system default with a new custom logo (`sysgamemanager_logo.ico`) applied to the main window and taskbar tray icon.
- **Startup Feedback UI:** Added a visual progress label and marquee progress bar to the startup form to indicate initialization status ("Preparing application...", "Loading user settings...").
- **Dynamic Launcher Logos:** Implemented automatic resolution of game icons directly from launcher executables (Steam, Epic, etc.) instead of relying on static placeholder images or fallback logos.
- **Cleaned UI Assets:** Removed unused legacy assets and placeholder images (e.g., specific launcher logos) in favor of dynamic generation.

### 📦 Asset & Data Handling
- **Plugin Support:** Configured the build system (`csproj`) to exclude `.cs` files from `Plugins/` while preserving folder structure for future extensibility.
- **Icon Storage:** Migrated launcher icons to Base64-encoded strings stored directly in the database/entity to ensure consistent display without external dependencies.

### 🔧 New Features
- **Open Install Folder:** Added a new menu action ("Start") that allows users to open the installation directory of a selected game. This includes proper validation and error handling for inaccessible paths.
- **Smart Home Telemetry Optimization:** Refactored smart home communication in `Program.cs` to run asynchronously (`Task`) without blocking the main UI thread, improving app responsiveness during launch.

### 🧹 Code Hygiene & Maintenance
- **Copilot Instructions:** Updated `.github/copilot-instructions.md` to enforce strict change management protocols (requires explicit instruction before modifications).
- **Error Handling:** Enhanced logging and exception handling within `LauncherService.cs` when reading registry keys or extracting icons, preventing crashes on permission-denied scenarios.
- **Script Updates:** Refactored frontend JavaScript (`api.js`, `app.js`) to utilize the new API handler for opening folders and removed hardcoded alert messages.

### 🧰 Build & Deployment
- **New CI/CD Workflow:** Added `.github/workflows/deploy.yml` to automate the release process. This workflow downloads assets from GitHub Releases and uploads them to a specified SFTP server, distinguishing between `stable` and `prerelease` channels based on the release type.
- **Git Ignore Updates:** Added `Plugins/` directory to `.gitignore`.