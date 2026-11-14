# System & Game Manager – Changelog

### 🚀 Core Features: Smart Image Management
- **SteamGridDB Integration:** Added `SteamGridDBService` to automatically fetch high-resolution wallpapers from SteamGridDB for games lacking local images.
- **Local Image Discovery:** Implemented logic (`FindGameImageInPictures`) to automatically locate game icons within the user's `Pictures` folder and associate them with installed games.
- **Dynamic Image Removal:** Users can now remove custom/local images via the context menu, triggering an automatic fallback lookup to SteamGridDB or local folders.
- **Local Cache Management:** Introduced a remote image cache mechanism in `WallpaperCropper` to download and store large external wallpapers locally for faster loading and offline use.

### 🔍 Image Handling & Fallback Logic
- **Smart Detection:** Improved the workflow in `SetGamesImage()` to prioritize existing local images over web URLs, with automatic SteamGridDB fallback when no image is found.
- **Error Resilience:** Enhanced error handling for external requests (`HttpRequestException`, `TaskCanceledException`) in both image fetching and wallpaper caching processes.
- **Asset Updates:** Replaced default placeholder images with a new `noimagefound.png` asset to indicate missing game icons clearly.

### 🖼️ Lively Wallpaper Plugin Improvements
- **Remote URL Caching:** The plugin now detects remote URLs (`IsRemoteImageUrl`) and caches them locally before applying, preventing network lag during wallpaper changes.
- **Cleanup Routine:** Added `CleanupExpiredCache()` to automatically remove old wallpaper cache files (30-day expiration) to prevent storage bloat.
- **Robust File Handling:** Implemented safe file locking and temporary file management when downloading large images to avoid corruption or permission errors.

### 🛠 Backend & API Refactoring
- **Config Updates:** Added `SteamGameGridDBConfig` for API key and base URL configuration; refactored Smarthome API structure (`ApiUrl` → `BaseUrl`).
- **Web API Handler:** Extended `WebApiHandler` to support new actions: `removeGameImage` (triggers SteamGridDB lookup) and `findGameOnPc` (scans local directories).
- **Environment Flags:** Updated build configuration in `global-config.cs` to mark the current state as "dev" for active development.

### 🎨 UI & Frontend Updates
- **Menu Enhancements:** Added new context menu options:
  - **"Eigenes Bild entfernen"** (Remove Custom Image): Clears local cache, triggering auto-fetch.
  - **"Automatische Bildersuche"** (Auto Search): Scans `Pictures` folder or SteamGridDB based on image availability.
- **CSS Adjustments:** Changed game card image rendering from `object-fit: cover` to `fill` to ensure full coverage without cropping issues.
- **Feedback Alerts:** Added JavaScript alerts when local image searches fail (`gameImageNotFound` response).