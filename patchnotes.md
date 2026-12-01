# System & Game Manager – Patchnotes

### 🛠 Architecture Refactoring
- **Plugin System Overhaul:** Replaced the monolithic, hardcoded `HotKey` and `LivelyWallpaper` implementations with a generic, hot-reloadable Plugin Manager (`/modules/PluginManager`). Plugins now run as isolated assemblies in their own `AssemblyLoadContext`.
- **Event-Driven State:** Introduced an `IEventBus` to decouple game state updates from UI handling. The previous direct dependencies between `GameAudioController` and `LivelyWallpaper` are replaced by events (`ActiveGameChangedEvent`).
- **WebView2 Restructuring:** `WebApiHandler` now supports dynamic plugin message routing and virtual host mappings for in-browser plugin UIs. Removed legacy direct API calls for hotkeys and screen management.
- **Solution Consolidation:** Merged the monolithic `.sln` file into a single project file (`.csproj`) to simplify dependency resolution for plugins.

### 🎨 Visual & UX Improvements
- **Plugin UI System:** The main application now acts as a host that can load and manage plugin UIs. Plugins inject their own content via `router.js` and communicate through the `pluginUi` namespace.
- **Theme Font Fix:** Restored the missing Google Fonts import for `Quicksand` in `index.html`.
- **Settings Page Cleanup:** Removed hardcoded sections for "Wallpaper" settings (default wallpaper path, Lively executable) and "HotKeys". These functionalities are now entirely managed by plugins within their own UI space.

### 📦 Asset & Data Handling
- **Plugin Lifecycle Management:** Added support for enabling/disabling plugins via `plugin-settings.json`. Failed plugins are recorded with error states in the manager.
- **Database Hygiene:** Removed internal logging output from table creation scripts and moved database configuration into the new module structure.
- **Configuration Updates:** Switched the app build state to `"dev"` in `global-config.cs` to enable diagnostic logging for WebView resources.

### 🔧 Technical Fixes & Utilities
- **Audio Monitoring Optimization:** The `GameAudioMonitoringService` now respects an audio override registry (`AudioOverrideRegistry`) instead of checking hotkey hooks directly, ensuring consistent audio routing during active key captures.
- **Error Handling:** Enhanced exception handling in plugin startup and WebView message routing. Frontend JavaScript errors are now captured via C# interceptors and logged through the `ErrorHandler`.
- **HotKey Hook Removal:** The global low-level keyboard hook (`HotKeyListener`) has been deprecated and removed from the core application logic. This functionality is now encapsulated entirely within the HotKeys plugin.
- **Lively Wallpaper Integration:** Migrated Lively Wallpaper management to a dedicated plugin (`LivelyWallpaperPlugin`). Direct references to `LivelyLocator` and `WallpaperCropper` in the host have been removed.

### 🧹 Code Hygiene & Cleanup
- **Removed Legacy Files:** Deleted `HotKeyListener.cs`, `LivelyLocator.cs`, `WindowsWallpaperService.cs`, and associated HotKey/Lively classes from the host project.
- **Unused Code Pruning:** Removed unused properties (`IsRemovedFromView`, `LegacyWallpaperScreen`) from the `Game` entity and cleaned up legacy UI handlers for screens, wallpapers, and hotkeys in JavaScript/C# files.
- **Dependency Reduction:** Removed `Cobra` and custom plugin folder references from the project file as they are no longer needed with the new Plugin Manager architecture.