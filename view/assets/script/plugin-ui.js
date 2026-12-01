(() => {
    const pendingRequests = new Map();
    const subscriptions = new Map();
    const loadedScripts = new Set();
    let requestSequence = 0;

    window.pluginUi = {
        loadPlugins() {
            window.chrome.webview.postMessage({ action: "getPluginScripts" });
        },

        loadScripts(plugins) {
            for (const plugin of plugins) {
                if (plugin.Error) {
                    console.error(`Could not load ${plugin.Name}: ${plugin.Error}`);
                    continue;
                }
                if (loadedScripts.has(plugin.Url)) continue;
                const script = document.createElement("script");
                script.src = plugin.Url;
                script.onerror = () => {
                    loadedScripts.delete(plugin.Url);
                    console.error(`Could not load plugin script: ${plugin.Url}`);
                };
                loadedScripts.add(plugin.Url);
                document.body.appendChild(script);
            }
        },

        request(pluginId, action, data) {
            const requestId = `${Date.now()}-${++requestSequence}`;
            return new Promise((resolve, reject) => {
                pendingRequests.set(requestId, { resolve, reject });
                try {
                    window.chrome.webview.postMessage({
                        action: "pluginMessage",
                        data: {
                            PluginId: pluginId,
                            RequestId: requestId,
                            Action: action,
                            Data: data ?? null
                        }
                    });
                } catch (error) {
                    pendingRequests.delete(requestId);
                    reject(error);
                }
            });
        },

        subscribe(pluginId, action, callback) {
            const key = `${pluginId}:${action}`;
            const listeners = subscriptions.get(key) ?? new Set();
            listeners.add(callback);
            subscriptions.set(key, listeners);
            return () => listeners.delete(callback);
        },

        resolveMessage(response) {
            const pending = pendingRequests.get(response.RequestId);
            if (!pending) return;
            pendingRequests.delete(response.RequestId);
            if (response.Success) pending.resolve(response.Data);
            else pending.reject(new Error(response.Error || "The plugin request failed."));
        },

        deliverMessage(message) {
            for (const callback of subscriptions.get(`${message.PluginId}:${message.Action}`) ?? []) {
                callback(message.Data);
            }
        }
    };
})();
