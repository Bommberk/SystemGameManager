loadSidebar();
loadPage("gamemanager");


// ***************************** //
// ******** GameManager ******** //
// ***************************** //
// Handle C# Responses
function setGameScanInProgress(inProgress)
{
    const button = document.getElementById("scanGamesButton");
    if (button) button.disabled = inProgress;
    const status = document.getElementById("scanGamesStatus");
    if (status) status.textContent = inProgress ? "Suche läuft…" : "";
    document.getElementById("sidebar").inert = inProgress;
    document.querySelectorAll(".gamemanager > section:not(.head)").forEach(section => {
        section.inert = inProgress;
    });
}

function scanGames()
{
    const button = document.getElementById("scanGamesButton");
    if (!button || button.disabled) return;
    setGameScanInProgress(true);
    try {
        api.scanGames();
    } catch (error) {
        console.error("Could not start game scan:", error);
        handleGameScanResult(false);
    }
}

function handleGameScanResult(success)
{
    if (success) {
        window.location.reload();
        return;
    }
    setGameScanInProgress(false);
    alert("Die Suche nach Spielen und Launchern ist fehlgeschlagen. Bitte erneut versuchen.");
}

function handleGames()
{
    const gameAmount = document.getElementById("gameAmount");
    if (!gameAmount) return;
    gameAmount.textContent = games.filter(game => !game.IsRemovedFromView).length;
    createGameList();
}

function handleLaunchers()
{
    const launcherAmount = document.getElementById("launcherAmount");
    if (!launcherAmount) return;
    launcherAmount.textContent = launchers.length;
    createLauncherList();
}
let audioDevices = [];
function handleAudioDevices(devices)
{
    audioDevices = devices;
    const audioDeviceSelection = document.getElementById("audioOutputDevice");
    if (!audioDeviceSelection) return;
    const selectedDevice = audioDeviceSelection.value;
    audioDeviceSelection.querySelectorAll("option:not(:first-child)").forEach(option => option.remove());
    devices.forEach(device => {
        const option = document.createElement("option");
        option.value = device;
        option.textContent = device;
        audioDeviceSelection.appendChild(option);
    });
    audioDeviceSelection.value = devices.includes(selectedDevice) ? selectedDevice : "";
}
function createLauncherList()
{
    const launcherList = document.getElementById("launcherlist");
    launcherList.innerHTML = "";
    launchers.forEach(launcher => {
        const launcherCard = document.createElement("div");
        launcherCard.className = "launcher card";
        let logoPath = launcher.IconBase64 || `../assets/images/launcher_logos/${launcher.SearchName}-logo.png`;
        launcherCard.innerHTML = `
            <img src="${logoPath}" alt="${launcher.Name} logo" onerror="this.src='../assets/images/launcher_logos/placeholder-logo.png';">
            <div class="infos">
                <h3>${launcher.Name}</h3>
                <p class="installpath">${launcher.InstallPath}</p>
            </div>
        `;
        launcherList.appendChild(launcherCard);
    });
}

function createCollapsableSections()
{
    console.log("Creating collapsable sections");
    const collapsableHeader = document.querySelectorAll("section.collapsable h2");
    console.log("Found collapsable sections:", collapsableHeader);
    collapsableHeader.forEach(header => {
        console.log("Processing collapsable section:", header);
        const dropIcon = '<i class="fa-solid fa-chevron-down"></i>';
        header.insertAdjacentHTML('beforeend', dropIcon);

        header.addEventListener("click", () => {
            header.parentElement.classList.toggle("collapsed");
        });
    });
}

function toggleSidebar()
{
    const sidebar = document.getElementById("sidebar");
    sidebar.classList.toggle("collapsed");
    const toggleButton = document.getElementById("toggleSidebarButton");
}

/**
 * @param {HTMLInputElement} element
 */
function changeValue(element, valueType)
{
    let value = element.value;
    document.getElementById(valueType + "Value").textContent = value;

    // slider styling
    const min = Number(element.min || 0);
    const max = Number(element.max || 100);
    const progress = max > min ? Math.max(0, Math.min(100, ((Number(value) - min) / (max - min)) * 100)) : 0;
    element.style.background = "linear-gradient(to right, var(--secondary-text-color) " + progress + "%, var(--primary-text-color) " + progress + "%)";
}


// ***************************** //
// ********* Settings ********** //
// ***************************** //

let userSettings = null;
let dynamicAudioSettings = null;

function handleUserSettings(settings) {
    if (!settings) return;
    userSettings = settings;
    const nameInput = document.getElementById("user-name");
    if (nameInput) nameInput.value = settings.Name ?? "";
    const enableBackgroundRunning = document.getElementById("enable-background-running");
    const closeToBackground = document.getElementById("close-to-background");
    const startWithWindows = document.getElementById("start-with-windows");
    const startInBackground = document.getElementById("start-in-background");
    if (enableBackgroundRunning && closeToBackground && startWithWindows && startInBackground) {
        enableBackgroundRunning.checked = settings.EnableBackgroundRunning ?? false;
        closeToBackground.checked = settings.CloseToBackground ?? false;
        startWithWindows.checked = settings.StartWithWindows ?? false;
        startInBackground.checked = settings.StartInBackground ?? false;
        updateBackgroundSettingsAvailability();
    }

    if (settings.Theme) {
        document.body.className = settings.Theme;
        localStorage.setItem("theme", settings.Theme);
        updateActiveThemeButton();
    }

}

function saveUserName() {
    const nameInput = document.getElementById("user-name");
    if (nameInput) api.setUserName(nameInput.value);
}

function updateActiveThemeButton() {
    const activeTheme = document.body.className || "dark";
    document.querySelectorAll(".theme-options button").forEach(button => {
        button.classList.toggle("active", button.id === `theme-button-${activeTheme}`);
    });
}

function changeTheme(theme) {
    document.body.className = theme;
    updateActiveThemeButton();
    localStorage.setItem('theme', theme);
    userSettings = { ...(userSettings ?? {}), Theme: theme };
    api.setUserTheme(theme);
}

function updateBackgroundSettingsAvailability() {
    const enableBackgroundRunning = document.getElementById("enable-background-running");
    const closeToBackground = document.getElementById("close-to-background");
    const startWithWindows = document.getElementById("start-with-windows");
    const startInBackground = document.getElementById("start-in-background");
    if (!enableBackgroundRunning || !closeToBackground || !startWithWindows || !startInBackground) return;

    const backgroundEnabled = enableBackgroundRunning.checked;
    closeToBackground.disabled = !backgroundEnabled;
    startInBackground.disabled = !backgroundEnabled || !startWithWindows.checked;

    if (closeToBackground.disabled) {
        closeToBackground.checked = false;
    }
    if (startInBackground.disabled) {
        startInBackground.checked = false;
    }
}

function saveBackgroundSettings() {
    updateBackgroundSettingsAvailability();
    const enableBackgroundRunning = document.getElementById("enable-background-running");
    const closeToBackground = document.getElementById("close-to-background");
    const startWithWindows = document.getElementById("start-with-windows");
    const startInBackground = document.getElementById("start-in-background");
    if (!enableBackgroundRunning || !closeToBackground || !startWithWindows || !startInBackground) return;

    api.setUserBackgroundSettings({
        EnableBackgroundRunning: enableBackgroundRunning.checked,
        CloseToBackground: closeToBackground.checked,
        StartWithWindows: startWithWindows.checked,
        StartInBackground: startInBackground.checked
    });
}

function handleDynamicAudioSettings(settings) {
    if (!settings) return;
    dynamicAudioSettings = settings;

    const enabled = document.getElementById("dynamic-audio-enabled");
    const options = document.getElementById("dynamic-audio-options");
    const loudSlider = document.getElementById("dynamic-audio-loud-slider");
    const quietSlider = document.getElementById("dynamic-audio-quiet-slider");
    const quietLevelSlider = document.getElementById("dynamic-audio-quiet-level-slider");
    const loudLevelSlider = document.getElementById("dynamic-audio-loud-level-slider");
    if (!enabled || !options || !loudSlider || !quietSlider || !quietLevelSlider || !loudLevelSlider) return;

    enabled.checked = settings.IsEnabled ?? false;
    loudSlider.value = settings.LoudGameMusicPercent ?? 30;
    quietSlider.value = settings.QuietGameMusicPercent ?? 100;
    quietLevelSlider.value = settings.QuietGameLevelDbfs ?? -26;
    loudLevelSlider.value = settings.LoudGameLevelDbfs ?? -4;
    changeValue(loudSlider, "dynamicAudioLoud");
    changeValue(quietSlider, "dynamicAudioQuiet");
    updateDynamicAudioThresholdControls();
    options.hidden = !enabled.checked;
}

function updateDynamicAudioThresholdControls(changedSlider) {
    const quietLevelSlider = document.getElementById("dynamic-audio-quiet-level-slider");
    const loudLevelSlider = document.getElementById("dynamic-audio-loud-level-slider");
    if (!quietLevelSlider || !loudLevelSlider) return;

    const quietLevel = Number(quietLevelSlider.value);
    const loudLevel = Number(loudLevelSlider.value);
    if (changedSlider === quietLevelSlider && quietLevel >= loudLevel) {
        loudLevelSlider.value = String(Math.min(0, quietLevel + 1));
    } else if (changedSlider === loudLevelSlider && loudLevel <= quietLevel) {
        quietLevelSlider.value = String(Math.max(-60, loudLevel - 1));
    } else if (quietLevel >= loudLevel) {
        quietLevelSlider.value = "-26";
        loudLevelSlider.value = "-4";
    }

    quietLevelSlider.min = "-60";
    quietLevelSlider.max = String(Number(loudLevelSlider.value) - 1);
    loudLevelSlider.min = String(Number(quietLevelSlider.value) + 1);
    loudLevelSlider.max = "0";
    changeValue(quietLevelSlider, "dynamicAudioQuietLevel");
    changeValue(loudLevelSlider, "dynamicAudioLoudLevel");
}

function saveDynamicAudioSettings() {
    const enabled = document.getElementById("dynamic-audio-enabled");
    const options = document.getElementById("dynamic-audio-options");
    const loudSlider = document.getElementById("dynamic-audio-loud-slider");
    const quietSlider = document.getElementById("dynamic-audio-quiet-slider");
    const quietLevelSlider = document.getElementById("dynamic-audio-quiet-level-slider");
    const loudLevelSlider = document.getElementById("dynamic-audio-loud-level-slider");
    if (!enabled || !options || !loudSlider || !quietSlider || !quietLevelSlider || !loudLevelSlider) return;

    options.hidden = !enabled.checked;
    dynamicAudioSettings = {
        IsEnabled: enabled.checked,
        LoudGameMusicPercent: Number(loudSlider.value),
        QuietGameMusicPercent: Number(quietSlider.value),
        QuietGameLevelDbfs: Number(quietLevelSlider.value),
        LoudGameLevelDbfs: Number(loudLevelSlider.value)
    };
    api.setDynamicAudioSettings(dynamicAudioSettings);
}
