# System & Game Manager – Changelog

### 🛠 Architecture Refactoring & Core Updates
- **High DPI Support:** Added `Application.SetHighDpiMode(HighDpiMode.SystemAware)` in `Program.cs` for better rendering on high-resolution displays.
- **Smart Home Module Integration:** Replaced legacy API with new `SmarthomeModule`, enabling device info sending via HTTP client (`HttpClient`) with timeout handling and improved error logging.
- **WebAPI Expansion:** Extended `WebApiHandler` to support dynamic audio configuration endpoints (`getDynamicAudioSettings`, `setDynamicAudioSettings`).

### 🎵 Dynamic Audio System (New Feature)
- **Real-Time Volume Adjustment:** Implemented `DynamicAudioService` to automatically adjust background music volume based on detected game audio levels.
- **Process-Specific Monitoring:** New `ProcessAudioService` captures and analyzes audio output per process ID using WASAPI loopback (`NAudio 3.x`).
- **Configurable Thresholds:** Added `DynamicAudioSettings` entity with sliders for:
  - Quiet/Loud music volume percentages.
  - Game level thresholds (dBFS) where adjustments begin/end.
- **Linear Interpolation:** Music volume scales linearly between quiet and loud game levels, preventing abrupt jumps in audio balance.
- **Hotkey Priority:** Dynamic audio respects active hotkey overrides; it only engages if no hotkey is currently set or if enabled alongside one.

### 🔊 Audio Engine Improvements
- **NAudio Upgrade:** Migrated to `NAudio 3.3` for enhanced audio capture capabilities.
- **Robust Error Handling:** Removed legacy volume getter methods in favor of exception-safe implementations within `DynamicAudioService`.
- **Smoothing Logic:** Integrated exponential moving average (EMA) smoothing (`0.35f factor`) to prevent jittery volume transitions.

### 🎨 UI Enhancements
- **New Settings Panel:** Added a dedicated "Dynamic Audio" section in the Game Manager with:
  - Toggle switch for enabling/disabling the feature.
  - Interactive sliders for music levels and game thresholds.
  - Real-time value displays (percentages and dBFS).
- **Layout Fixes:** Removed hardcoded height limits on audio settings container (`max-height: 300px` → `none`) to accommodate new controls.

### 🧹 Maintenance & Dependencies
- **Build Optimization:** Excluded `Plugins/**/*` from default MSBuild item inclusion to prevent accidental inclusion of unintended plugin files.
- **SQLite Updates:** Added `SQLitePCLRaw.lib.e_sqlite3` and updated `Microsoft.Data.Sqlite` to `10.0.5`.
- **Code Hygiene:** Consolidated static usings in `Program.cs` and removed redundant controllers in debug builds.

### 📝 Environment Note
- Development environment flag (`global-config.cs`) now defaults to `"dev"` while maintaining `"production"` logic for release builds.