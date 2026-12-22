# System & Game Manager

System & Game Manager is a Windows desktop app for managing installed games, launchers, and game-related audio settings through a local WebView2 interface.

This README describes the current source; the latest release may not include every feature yet.

## Working Features

### 1) Detect games and launchers
- Finds supported launchers such as Steam, Epic Games Launcher, GOG Galaxy, Ubisoft Connect, EA App, Battle.net, Rockstar Games Launcher, Origin, Minecraft Launcher, and CurseForge.
- Uses Windows registry entries, known launcher paths, and Steam library folders to locate installed games.
- Combines duplicate game entries by installation path.
- Use the refresh icon next to the game and launcher counts to scan again; the interface reloads when the scan finishes.

### 2) Manage the game library
- Browse, search, filter, select, and hide games.
- Open a game's installation folder from its menu.
- Save per-game music volume, game volume, audio output device, and custom game artwork in SQLite.
- Apply an audio configuration to multiple selected games.

### 3) Automate audio while gaming
- Detects the active game from the foreground window and its process path.
- Adjusts Spotify's volume and can switch the Windows default audio output device according to the game's settings.
- Restores the previous music volume and output device when the game is no longer active.
- Optional Dynamic Audio adjusts Spotify's volume based on the active game's audio level. Configure the quiet and loud music levels and game-level thresholds in Game Manager.
- The game-volume setting is stored, but is not yet applied by the automatic monitor.

### 4) Extend the app with plugins
- Load compatible plugins from `%LOCALAPPDATA%\SystemGameManager\Plugins`.
- Plugins can add their own interface and respond to active-game changes.
- The separately installed HotKeys plugin can provide audio modes and global or game-specific shortcuts; it is not built into the main app.
- See the [plugin documentation](modules/PluginManager/README.md) for installation and development details. Plugins run with the app's permissions, so install only plugins you trust.

### 5) Set user preferences
- Change the app theme using the existing Dark, Light, Red, Pink, and Yellow settings.
- Enable background running and choose whether closing the window keeps the app in the system tray. Independently enable Windows startup, with an option to start in the background when background running is enabled.
- Launching the app again opens the existing window, including when it is running in the system tray.
- Optionally save a user name. User preferences are stored locally in the SQLite database; login and registration are not implemented.
- Installed builds check for updates at startup.

## Preview

There are currently no screenshots in `assets/screenshots`. Add screenshots there when they are available.

## How to use (User)

1. Open the [latest release](https://github.com/Bommberk/SystemGameManager/releases/latest).
2. Download and run `SystemGameManager-win-Setup.exe`.
3. Install and launch System & Game Manager.
4. Review the detected library, select games, and save their audio settings. Use Spotify for automatic music-volume control.
5. Optionally enable Dynamic Audio in **Game Manager**, or adjust the theme and startup behavior under **Settings**.

Install compatible plugins separately as described in the [plugin documentation](modules/PluginManager/README.md).

## How to use (Dev)

Requirements: Windows 10 or 11, the .NET 10 SDK, and the Microsoft Edge WebView2 Runtime.

```powershell
git clone https://github.com/Bommberk/SystemGameManager.git
cd SystemGameManager
dotnet restore
dotnet run
```

Use `git pull` inside the repository to update it. Open `SystemGameManager.slnx` or `SystemGameManager.csproj` in your editor, or publish a Windows build with:

```powershell
dotnet publish -c Release -r win-x64 --self-contained false
```

Debug builds skip the initial game scan; use the refresh button in Game Manager to scan. They also use a separate development database in `../Datenbank/systemgamemanager.db`.

## How it works

- In production, the app scans on startup: it checks known registry locations and launcher folders, reads Steam library folders when available, and combines matching game paths. A manual refresh starts another scan.
- Game, audio, and user settings are persisted in a local SQLite database.
- When background running and close-to-background are enabled, closing the window hides the app to its system-tray icon. Windows startup is independently registered for the current user; starting in the background also requires background running.
- While the app is running, it checks the foreground process path to recognize a configured game and applies the supported Spotify-volume and output-device settings. Dynamic Audio can adjust music volume as the game's audio level changes.
- When no configured game is active, it restores the previous music volume and output device.
- The interface is an HTML/CSS/JavaScript app displayed in WebView2; its JavaScript API sends requests to the C# backend. Enabled, compatible plugins start with the app and can provide their own UI and event handlers.

The production database is normally stored at `%AppData%\SystemGameManager\systemgamemanager.db`. The schema template is in `modules/Database/`.

## Coming next

These items are described in [programm-requirements.md](.github/programm-requirements.md) and are not all implemented yet:

### 1) More audio management
- Support audio settings for chat applications such as Discord and TeamSpeak.
- Add reusable core audio profiles, such as music-focused and story-focused modes, with automatic changes while gaming.
- Expand shortcuts for switching profiles and output devices (the optional HotKeys plugin provides separate shortcut functionality).

### 2) System information
- Add a view or plugin for PC and system information.

## Current limitations

- Login and registration, and dedicated core music profiles, are not implemented.
- Automatic music-volume control currently targets Spotify.
- Games hidden from the library cannot currently be restored through the UI.
- The **Start** menu action is not implemented.
- Game-volume values are stored but are not yet applied by the automatic monitor.
- Launcher discovery may miss custom or non-standard installations.
- Scanning while a game drive is unavailable can remove settings for games on that drive.

## Technologies

- C# / .NET 10 / Windows Forms
- Microsoft WebView2
- SQLite (`Microsoft.Data.Sqlite`)
- NAudio
- Velopack

## License

No license file is currently included in this repository.
