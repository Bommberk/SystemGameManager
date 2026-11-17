# System & Game Manager – Changelog

### 🛠 Architecture Refactoring
- **HID Hooking:** Rewrote `HotKeyListener` to support raw input hooks (`RawInput`) for capturing HID buttons (gamepad triggers, macros) alongside standard keyboard keys.
- **Thread Safety:** Migrated capture timeout logic from a thread pool timer to a UI-thread `System.Windows.Forms.Timer` to prevent potential deadlocks and ensure responsive modals.
- **Error Handling:** Added comprehensive exception handling in the hotkey callback; critical failures are now logged via `ErrorHandler` instead of crashing the hook process.

### 🎨 Visual & UX Improvements
- **Feature Announcement:** Updated documentation to explicitly state support for capturing keyboard keys and HID buttons, including macro reports from compatible gaming peripherals.
- **Modal Behavior:** Improved hotkey capture modal by automatically cancelling any active capture session when the close button is clicked or the window loses focus.

### 🔧 Technical Fixes & Utilities
- **Cancellation Logic:** Implemented `CancelHotKeyCapture` in the backend and corresponding JS API calls to handle edge cases where the user closes the UI before finishing key recording.
- **Legacy HID Support:** Added fallback hashing logic for older HID devices that do not report usage pages correctly, ensuring backward compatibility.
- **Code Cleanup:** Consolidated `pressedKeys` and `hookPressedKeys` states to accurately distinguish between auto-repeat events, true presses, and momentary glitches.

### 📦 Asset & Data Handling
- **Config Update:** Bumped application version state from `stable` to `dev` in `global-config.cs` to reflect current development status.