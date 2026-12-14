/**
 * @typedef {Object} Launcher
 * @property {string} Name
 * @property {string} SearchName
 * @property {string} StdInstallPath
 * @property {string} InstallPath
 * @property {string} StdGameFoldersPath
 * @property {(string[]|null)} GameFolderPath
 * @property {(string|null)} StdLibraryFilePath
 * @property {(string|null)} DirectRegistryKey
 * @property {(string|null)} IconBase64
 */
/** @type {Launcher[]} */
let launchers = [];

/**
 * @typedef {Object} Game
 * @property {string} Name
 * @property {string} SerializedGameName
 * @property {string} InstallFolderPath
 * @property {string} ExePath
 * @property {string} ProzessName
 * @property {(number|null)} MusicVolumePercent
 * @property {(number|null)} GameVolumePercent
 * @property {(string|null)} AudioOutputDevice
 * @property {(string|null)} GameImage
 * @property {(boolean)} IsRemovedFromView
 */
/** @type {Game[]} */
let games = [];

// API
const api = {
    getGames() {
        window.chrome.webview.postMessage({
            action: "getGames"
        });
    },
    getLaunchers() {
        window.chrome.webview.postMessage({
            action: "getLaunchers"
        });
    },
    scanGames() {
        window.chrome.webview.postMessage({
            action: "scanGames"
        });
    },
    getAudioDevices() {
        window.chrome.webview.postMessage({
            action: "getAudioDevices"
        });
    },
    setGames(data){
        window.chrome.webview.postMessage({
            action: "setGames",
            data: data
        });
    },
    changeGameImage(game){
        window.chrome.webview.postMessage({
            action: "changeGameImage",
            data: game
        });
    },
    removeGameImage(game){
        window.chrome.webview.postMessage({
            action: "removeGameImage",
            data: game
        });
    },
    findGameImageOnPc(game){
        window.chrome.webview.postMessage({
            action: "findGameImageOnPc",
            data: game
        });
    },
    openInstallFolder(gameName){
        window.chrome.webview.postMessage({
            action: "openInstallFolder",
            data: gameName
        });
    },
    removeGameFromView(game){
        window.chrome.webview.postMessage({
            action: "removeGameFromView",
            data: game
        });
    },
    getUserSettings(){
        window.chrome.webview.postMessage({
            action: "getUserSettings"
        });
    },
    getDynamicAudioSettings(){
        window.chrome.webview.postMessage({
            action: "getDynamicAudioSettings"
        });
    },
    setUserName(name){
        window.chrome.webview.postMessage({
            action: "setUserName",
            data: { Name: name }
        });
    },
    setUserTheme(theme){
        window.chrome.webview.postMessage({
            action: "setUserTheme",
            data: { Theme: theme }
        });
    },
    setUserBackgroundSettings(settings){
        window.chrome.webview.postMessage({
            action: "setUserBackgroundSettings",
            data: settings
        });
    },
    setDynamicAudioSettings(settings){
        window.chrome.webview.postMessage({
            action: "setDynamicAudioSettings",
            data: settings
        });
    },
};

// Antwort von C#
window.apiResponse = function (response) {

    try{
        switch (response.action) {
            case "getGames":
                games = response.data;
                handleGames();
                break;
            case "getLaunchers":
                launchers = response.data;
                handleLaunchers();
                break;
            case "scanGames":
                handleGameScanResult(response.data.success);
                break;
            case "getAudioDevices":
                handleAudioDevices(response.data);
                break;
            case "gameImageChanged":
                handleChangedGameImage(response.data.SerializedGameName, response.data.GameImage);
                break;
            case "gameImageNotFound":
                alert(`Kein passendes Bild für "${response.data.GameName}" im Pictures-Ordner gefunden.`);
                break;
            case "getUserSettings":
                handleUserSettings(response.data);
                break;
            case "getDynamicAudioSettings":
                handleDynamicAudioSettings(response.data);
                break;
            case "getPluginScripts":
                window.pluginUi.loadScripts(response.data);
                break;
            case "pluginMessageResponse":
                window.pluginUi?.resolveMessage(response.data);
                break;
            case "pluginUiMessage":
                window.pluginUi?.deliverMessage(response.data);
                break;
            default:
                console.error(`Unknown action: ${response.action}`);
        }
    }catch (error) {
        console.error("Error handling response:", error);
    }
};

function getGameBySerializedName(serializedName)
{
    return games.find(game => game.SerializedGameName === serializedName);
}

// Anfrage schicken
api.getGames();
api.getLaunchers();
api.getAudioDevices();
api.getUserSettings();
api.getDynamicAudioSettings();