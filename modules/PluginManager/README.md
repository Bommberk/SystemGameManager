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
  "description": "Verwaltung von globalen Hotkeys",
  "author": "SystemGameManager",
  "version": "1.0.0",
  "apiVersion": "1.0",
  "minCoreVersion": "0.6.0",
  "entryAssembly": "HotKeys.dll",
  "entryType": "HotKeys.HotKeysPlugin",
  "ui": {
    "enabled": true,
    "entryPage": "view/pages/settings.html",
    "icon": "view/assets/icon.png"
  }
}
```

`version`, `apiVersion`, and `minCoreVersion` use the .NET `Version` format.
The host currently supports plugin API `1.0`; the API version must match exactly.
`minCoreVersion` is compared to the running SystemGameManager version.
`entryAssembly`, `ui.entryPage`, and `ui.icon` must resolve to files inside the
plugin directory. When `ui.enabled` is true, the entry page and icon must exist.
Invalid manifests and incompatible versions are recorded in the application
log and plugin status.

## Running the SmartHome plugin in development

The SmartHome plugin project references the host project and implements
`IPlugin`. Building the solution in Debug copies its output and manifest to
`%LOCALAPPDATA%\SystemGameManager\Plugins\SmartHomePlugin\`. Start the main
application to load it; `StartAsync` sends the device information to the
configured SmartHome API. Closing the application stops the plugin, while
closing to the system tray leaves it running with the host.

## Lifecycle and status

Implement `IPlugin.StartAsync` and `IPlugin.StopAsync`. The context provides the
plugin ID and its persistent data directory. Plugins are enabled by default;
user overrides are persisted separately from the plugin files.

The host can retrieve plugin status with `GetPlugins()` and change the
persisted enabled state with `SetEnabledAsync(pluginId, isEnabled)`. The
settings UI and WebView integration are not part of this initial manager.

## Host services and plugin UI

Plugins reference the main application project and can call its public classes
and methods directly; no service-injection layer is required. `PluginContext`
provides the plugin ID and persistent data directory, not a service container.
Because plugins run in-process with the application's permissions, they are
trusted code, not sandboxed extensions. Public APIs should therefore be
versioned carefully so plugin compatibility remains predictable.

The `ui` section is currently parsed, validated, and included in plugin status;
it does not yet create a navigation item or load the page. The WebView currently
uses the host application's `api.js` and `WebApiHandler` action dispatcher.
Plugin UI support should add a host-managed page route and a namespaced message
dispatcher that verifies the plugin is enabled and routes messages to the
plugin or public host functionality. A WebView page cannot call C# methods
directly; it must communicate through this bridge. Plugins should not edit the
host's `index.html` or `api.js` directly.
