(() => {
    const pluginId = "de.systemgamemanager.hotkeys";
    let hotKeys = [];

    function escapeHtml(text) {
        const element = document.createElement("span");
        element.textContent = text ?? "";
        return element.innerHTML;
    }

    function getRoot() {
        return document.querySelector(`.hotkeys-plugin[data-plugin-root="${pluginId}"]`);
    }

    async function refreshHotKeys() {
        hotKeys = await window.pluginUi.request(pluginId, "getHotKeys");
        const list = getRoot()?.querySelector("[data-hotkeys-list]");
        if (!list) return;

        list.replaceChildren();
        hotKeys.forEach((hotKey, index) => {
            const row = document.createElement("tr");
            row.innerHTML = `
                <td>${escapeHtml(hotKey.Name)}</td>
                <td>${hotKey.MusicVolumePercent ?? "-"}</td>
                <td>${hotKey.GameVolumePercent ?? "-"}</td>
                <td>${escapeHtml(hotKey.AudioOutputDevice ?? "-")}</td>
                <td class="hotkeys-description" title="${escapeHtml(hotKey.Description ?? "")}">${escapeHtml(hotKey.Description ?? "")}</td>
                <td>${escapeHtml(hotKey.KeyDisplay)}</td>
                <td><button type="button" data-hotkeys-delete="${index}">Delete</button></td>`;
            list.appendChild(row);
        });
    }

    async function openModal(root) {
        const form = root.querySelector("[data-hotkeys-form]");
        form.reset();
        form.elements.keyCodes.value = "";
        root.querySelector("[data-hotkeys-modal]").hidden = false;
        const devices = await window.pluginUi.request(pluginId, "getAudioDevices");
        const selector = form.elements.device;
        selector.replaceChildren(new Option("(unchanged)", ""));
        devices.forEach(device => selector.add(new Option(device, device)));
    }

    async function closeModal(root) {
        root.querySelector("[data-hotkeys-modal]").hidden = true;
        await window.pluginUi.request(pluginId, "cancelHotKeyCapture");
    }

    async function saveHotKey(root, event) {
        event.preventDefault();
        const form = root.querySelector("[data-hotkeys-form]");
        const keyCodes = form.elements.keyCodes.value;
        if (!keyCodes) {
            alert("Please capture a key or key combination first.");
            return;
        }

        const numberOrNull = value => value === "" ? null : Math.min(100, Math.max(0, Number.parseInt(value, 10)));
        try {
            hotKeys = await window.pluginUi.request(pluginId, "saveHotKey", {
                Name: form.elements.name.value.trim(),
                MusicVolumePercent: numberOrNull(form.elements.music.value),
                GameVolumePercent: numberOrNull(form.elements.game.value),
                AudioOutputDevice: form.elements.device.value || null,
                Description: form.elements.description.value || null,
                KeyCodes: keyCodes,
                GameSerializedName: null
            });
            await closeModal(root);
            await refreshHotKeys();
        } catch (error) {
            alert(error.message);
        }
    }

    function initialize(root) {
        root.addEventListener("click", async event => {
            if (event.target.closest("[data-hotkeys-add]")) {
                await openModal(root);
            } else if (event.target.closest("[data-hotkeys-close]")) {
                await closeModal(root);
            } else if (event.target.closest("[data-hotkeys-capture]")) {
                const form = root.querySelector("[data-hotkeys-form]");
                form.elements.keyDisplay.value = "Press keys...";
                await window.pluginUi.request(pluginId, "startHotKeyCapture");
            } else if (event.target.matches("[data-hotkeys-delete]")) {
                const hotKey = hotKeys[Number(event.target.dataset.hotkeysDelete)];
                if (hotKey) {
                    hotKeys = await window.pluginUi.request(pluginId, "deleteHotKey", { Name: hotKey.Name });
                    await refreshHotKeys();
                }
            }
        });
        root.querySelector("[data-hotkeys-form]").addEventListener("submit", event => saveHotKey(root, event));
        refreshHotKeys().catch(error => alert(error.message));
    }

    window.addEventListener("plugin-ui-loaded", event => {
        if (event.detail.pluginId === pluginId && event.detail.kind === "component") {
            const root = document.querySelector(`[data-plugin-root="${pluginId}"]`);
            if (root) initialize(root);
        }
    });

    window.addEventListener("plugin-ui-unmount", event => {
        if (event.detail.pluginId === pluginId) {
            window.pluginUi.request(pluginId, "cancelHotKeyCapture").catch(console.error);
        }
    });

    window.pluginUi.subscribe(pluginId, "hotKeyCaptured", data => {
        const root = getRoot();
        if (!root) return;
        const form = root.querySelector("[data-hotkeys-form]");
        form.elements.keyDisplay.value = data.KeyDisplay;
        form.elements.keyCodes.value = data.KeyCodes;
    });
})();
