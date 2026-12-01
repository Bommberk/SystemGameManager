# Plugin Manager

The plugin manager loads installed plugins when the main window starts. Plugin
assemblies reference the main SystemGameManager project and implement `IPlugin`.
Each plugin is loaded in its own collectible `AssemblyLoadContext`; the host
assembly is shared so the plugin and host use the same `IPlugin` type.

## Installed plugin layout

Install each plugin in its own directory under:

```text
%LOCALAPPDATA%\SystemGameManager\Plugins\<Id>\
```

The directory must contain `plugin.json`, the entry assembly, and any
dependencies required by that assembly. The manager stores plugin-specific data in
`%LOCALAPPDATA%\SystemGameManager\PluginData\<Id>\` and enabled-state overrides
in `%LOCALAPPDATA%\SystemGameManager\plugin-settings.json`.

## Manifest

`plugin.json` uses this shape:

```json
{
  "id": "de.systemgamemanager.hotkeys",
  "name": "HotKeys",
  "description": "Manage global hotkeys",
  "author": "SystemGameManager",
  "version": "1.0.0",
  "apiVersion": "1.0",
  "minCoreVersion": "0.6.0",
  "entryAssembly": "HotKeysPlugin.dll",
  "entryType": "HotKeysPlugin.HotKeysPlugin"
}
```

`version`, `apiVersion`, and `minCoreVersion` use the .NET `Version` format.
The host currently supports plugin API `1.0`; the API version must match exactly.
`minCoreVersion` is compared to the running SystemGameManager version.
`entryAssembly` must resolve to a file inside the plugin directory.
Invalid manifests and incompatible versions are recorded in the application
log and plugin status.

## Running the SmartHome plugin in development

The SmartHome plugin project references the host project and implements
`IPlugin`. Building the solution in Debug copies its output and manifest to
`%LOCALAPPDATA%\SystemGameManager\Plugins\SmartHomePlugin\`. Start the main
application to load it; `StartAsync` sends the device information to the
configured SmartHome API. Closing the application stops the plugin, while
closing to the system tray leaves it running with the host.

## Running the HotKeys plugin in development

The HotKeys implementation lives in `Plugins/HotKeysPlugin` as a separate
project. It implements the generic `IPluginMessageHandler` contract; the host
does not contain HotKeys-specific routes or service dependencies. The plugin
owns its settings fragment, scripts, styles, keyboard hook, and SQLite access.
Its `router.js` handles page changes and loads `api.js` for backend messages
and `app.js` for settings UI logic.
Build the project or solution in Debug to copy the assembly, manifest, and
`view/` files to `%LOCALAPPDATA%\SystemGameManager\Plugins\HotKeysPlugin\`,
then restart the application. The keyboard hook is started and stopped by the
plugin lifecycle; plugin startup must run on the WinForms UI thread because it
owns a message-loop-bound raw-input window.

## Running the Lively Wallpaper plugin in development

The Lively Wallpaper implementation lives in `Plugins/LivelyWallpaperPlugin`.
It owns wallpaper detection, settings, screen selection, and retrying Lively
commands. Build `Plugins/LivelyWallpaperPlugin/LivelyWallpaperPlugin.csproj` in
Debug to copy the assembly, manifest, and UI files into
`%LOCALAPPDATA%\SystemGameManager\Plugins\LivelyWallpaperPlugin\`.

The host polls the active game as before, but publishes an `ActiveGameChangedEvent`
only when the state actually changes. The plugin also reads the current snapshot
when it starts, so a change that occurred while it was stopped is not lost.
Wallpaper settings are stored in the plugin's data directory.

## Lifecycle and status

Implement `IPlugin.StartAsync` and `IPlugin.StopAsync`. The context provides the
plugin ID, its persistent data directory, the shared application event bus, and a
read-only active-game state source. Subscribe to an event with
`context.EventBus.Subscribe<TEvent>(handler)` and dispose the returned subscription
when it is no longer needed. The event bus is shared with application services;
`ActiveGameChangedEvent` is one event type, not a plugin-specific event mechanism.
It delivers notifications synchronously on the publishing thread, while the
active-game source's snapshot provides the current state. Plugins are enabled by
default; user overrides are persisted separately from the plugin files.
Concrete event types belong to their owning module's `Event` directory; the
shared event bus only publishes and distributes them.

The host can retrieve plugin status with `GetPlugins()` and change the
persisted enabled state with `SetEnabledAsync(pluginId, isEnabled)`.

## Plugin UI and messages

For each running plugin, the host loads `view/assets/script/router.js` if that
file exists. Plugins without a UI do not need this file. The manifest has no
`ui` section. Plugins that used the previous HTML entry point must be updated
to provide `router.js`; pages and sidebar entries are no longer added automatically.
Plugin resource hosts are prepared before the main page loads; restart the
application after installing a plugin with a UI.

The plugin's script owns its UI: it may load its other files and insert elements
into the main application. Use `document.currentScript.src` during startup as
the base URL for plugin resources. The router sets `window.currentPage` after
loading a page and dispatches `page-loaded` with `event.detail.page`. Register
the listener and then check `window.currentPage`, since the plugin can start
after the first page was loaded. Plugins are responsible for cleaning up
when the page changes and for handling asynchronous loads that finish late.

Plugin scripts use `window.pluginUi.request(pluginId, action, data)` to send
namespaced messages to their `IPluginMessageHandler`, and can publish messages
to the UI through its `MessageToUi` event. The host routes UI requests only to
running plugins. Plugins may reference the host project and its public APIs.
Plugins run in-process with the application's permissions and are trusted code,
not sandboxed extensions. Public APIs should therefore be versioned carefully.

The main application remains usable without the HotKeys plugin. Plugin UI and
plugin message handling are generic host capabilities; plugins should not edit
the host's `index.html` or `api.js` directly.
