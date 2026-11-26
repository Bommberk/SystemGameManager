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
  "entryType": "HotKeysPlugin.HotKeysPlugin",
  "ui": {
    "enabled": true,
    "entryPage": "view/components/settings.html",
    "icon": "view/assets/icon.svg"
  }
}
```

`version`, `apiVersion`, and `minCoreVersion` use the .NET `Version` format.
The host currently supports plugin API `1.0`; the API version must match exactly.
`minCoreVersion` is compared to the running SystemGameManager version.
`entryAssembly`, `ui.entryPage`, and `ui.icon` must resolve to files inside the
plugin directory. When `ui.enabled` is true, `entryPage` must be an HTML file
under `view/`, and both the entry page and icon must exist.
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

The HotKeys implementation lives in `Plugins/HoteKeysPlugin` as a separate
project. It implements the generic `IPluginMessageHandler` contract; the host
does not contain HotKeys-specific routes or service dependencies. The plugin
owns its settings fragment, scripts, styles, keyboard hook, and SQLite access.
Build the project or solution in Debug to copy the assembly, manifest, and
`view/` files to `%LOCALAPPDATA%\SystemGameManager\Plugins\HotKeysPlugin\`,
then restart the application. The keyboard hook is started and stopped by the
plugin lifecycle; plugin startup must run on the WinForms UI thread because it
owns a message-loop-bound raw-input window.

## Lifecycle and status

Implement `IPlugin.StartAsync` and `IPlugin.StopAsync`. The context provides the
plugin ID and its persistent data directory. Plugins are enabled by default;
user overrides are persisted separately from the plugin files.

The host can retrieve plugin status with `GetPlugins()` and change the
persisted enabled state with `SetEnabledAsync(pluginId, isEnabled)`. The
settings UI and WebView integration are not part of this initial manager.

## Plugin UI and messages

When `ui.enabled` is true, the host loads the manifest's HTML entry page as a
fragment in the settings page. Plugin HTML can reference its own scripts and
styles relative to that file. HTML files under `view/pages/` are discovered as
standalone pages and added to the sidebar; their scripts and styles resolve
relative to each page.

Plugin scripts use `window.pluginUi.request(pluginId, action, data)` to send
namespaced messages to their `IPluginMessageHandler`, and can publish messages
to the UI through its `MessageToUi` event. The host routes UI requests only to
running plugins. Plugins may reference the host project and its public APIs;
`PluginContext` provides the plugin ID and persistent data directory, not a
service container. Plugins run in-process with the application's permissions
and are trusted code, not sandboxed extensions. Public APIs should therefore
be versioned carefully.

The main application remains usable without the HotKeys plugin. Plugin UI and
plugin message handling are generic host capabilities; plugins should not edit
the host's `index.html` or `api.js` directly.
