(() => {
    const pendingRequests = new Map();
    const subscriptions = new Map();
    const loadedScripts = new Map();
    const loadedStyles = new Set();
    const activePluginIds = new Set();
    let requestSequence = 0;

    function postHostMessage(action, data) {
        window.chrome.webview.postMessage({ action, data });
    }

    function resolveAsset(baseUri, path) {
        if (!path || /^(?:[a-z]+:|\/\/|#|data:)/i.test(path)) return path;
        return new URL(path, baseUri).href;
    }

    function loadStyle(href) {
        if (loadedStyles.has(href)) return Promise.resolve();
        loadedStyles.add(href);
        return new Promise((resolve, reject) => {
            const link = document.createElement("link");
            link.rel = "stylesheet";
            link.href = href;
            link.onload = resolve;
            link.onerror = () => reject(new Error(`Could not load plugin stylesheet: ${href}`));
            document.head.appendChild(link);
        });
    }

    function loadScript(src) {
        if (loadedScripts.has(src)) return loadedScripts.get(src);
        const promise = new Promise((resolve, reject) => {
            const script = document.createElement("script");
            script.src = src;
            script.onload = resolve;
            script.onerror = () => reject(new Error(`Could not load plugin script: ${src}`));
            document.body.appendChild(script);
        });
        loadedScripts.set(src, promise);
        return promise;
    }

    async function renderFragment(target, resource, kind) {
        const template = document.createElement("template");
        template.innerHTML = resource.Html;
        const styles = [];
        const scripts = [];

        for (const link of template.content.querySelectorAll('link[rel="stylesheet"][href]')) {
            styles.push(loadStyle(resolveAsset(resource.BaseUri, link.getAttribute("href"))));
            link.remove();
        }

        for (const script of template.content.querySelectorAll("script")) {
            if (script.src) {
                scripts.push(loadScript(resolveAsset(resource.BaseUri, script.getAttribute("src"))));
            } else if (script.textContent.trim()) {
                const inlineScript = document.createElement("script");
                inlineScript.textContent = script.textContent;
                scripts.push(Promise.resolve().then(() => document.body.appendChild(inlineScript)));
            }
            script.remove();
        }

        for (const element of template.content.querySelectorAll("[src], [href]")) {
            for (const attribute of ["src", "href"]) {
                const value = element.getAttribute(attribute);
                if (value) element.setAttribute(attribute, resolveAsset(resource.BaseUri, value));
            }
        }

        target.replaceChildren(template.content);
        await Promise.all([...styles, ...scripts]);
        activePluginIds.add(resource.PluginId);
        window.dispatchEvent(new CustomEvent("plugin-ui-loaded", {
            detail: { pluginId: resource.PluginId, kind }
        }));
    }

    function unmount() {
        for (const pluginId of activePluginIds) {
            window.dispatchEvent(new CustomEvent("plugin-ui-unmount", { detail: { pluginId } }));
        }
        activePluginIds.clear();
    }

    window.pluginUi = {
        request(pluginId, action, data) {
            const requestId = `${Date.now()}-${++requestSequence}`;
            return new Promise((resolve, reject) => {
                pendingRequests.set(requestId, { resolve, reject });
                postHostMessage("pluginMessage", {
                    PluginId: pluginId,
                    RequestId: requestId,
                    Action: action,
                    Data: data ?? null
                });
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
        },

        loadSettingsComponents() {
            postHostMessage("getPluginUiComponents");
        },

        async loadComponents(components) {
            const section = document.querySelector("[data-plugin-settings]");
            const content = section?.querySelector("[data-plugin-settings-content]");
            if (!section || !content) return;

            unmount();
            content.replaceChildren();
            section.hidden = components.length === 0;
            for (const component of components) {
                const mount = document.createElement("div");
                mount.className = "plugin-settings-content";
                mount.dataset.pluginRoot = component.PluginId;
                content.appendChild(mount);
                if (component.Error) {
                    mount.textContent = `Could not load ${component.Name}: ${component.Error}`;
                    continue;
                }
                await renderFragment(mount, component, "component");
            }
        },

        loadPages() {
            postHostMessage("getPluginPages");
        },

        populatePages(plugins) {
            const list = document.getElementById("plugin-pages");
            if (!list) return;
            list.replaceChildren();
            for (const plugin of plugins) {
                for (const page of plugin.Pages) {
                    const item = document.createElement("li");
                    const button = document.createElement("button");
                    button.type = "button";
                    button.textContent = `${plugin.Name}: ${page.Title}`;
                    button.addEventListener("click", () => {
                        this.unmount();
                        postHostMessage("getPluginPage", {
                            PluginId: plugin.PluginId,
                            PagePath: page.Path
                        });
                    });
                    item.appendChild(button);
                    list.appendChild(item);
                }
            }
        },

        async loadStandalonePage(resource) {
            const page = document.getElementById("page");
            if (!page) return;
            page.replaceChildren();
            const title = document.createElement("h2");
            title.textContent = resource.Title;
            page.appendChild(title);
            const content = document.createElement("div");
            content.className = "plugin-page-content";
            content.dataset.pluginRoot = resource.PluginId;
            page.appendChild(content);
            await renderFragment(content, resource, "page");
        },

        showError(error) {
            alert(error || "The plugin page could not be loaded.");
        },

        unmount
    };
})();
