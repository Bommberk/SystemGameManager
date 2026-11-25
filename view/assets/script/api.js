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
 * @property {(number)} LivelyWallpaperScreen
 */
/** @type {Game[]} */
let games = [];

/**
 * @typedef {Object} HotKey
 * @property {string} Name
 * @property {(string|null)} Description
 * @property {(number|null)} MusicVolumePercent
 * @property {(number|null)} GameVolumePercent
 * @property {(string|null)} AudioOutputDevice
 * @property {string} KeyCodes
 * @property {(string|null)} GameSerializedName
 * @property {string} KeyDisplay
 */
/** @type {HotKey[]} */
let hotKeys = [];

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
    removeGameFromView(game){
        window.chrome.webview.postMessage({
            action: "removeGameFromView",
            data: game
        });
    },
    openInstallFolder(gameName){
        window.chrome.webview.postMessage({
            action: "openInstallFolder",
            data: gameName
        });
    },
    getScreens(){
        window.chrome.webview.postMessage({
            action: "getScreens"
        });
    },
    getScreenForGame(game){
        window.chrome.webview.postMessage({
            action: "getScreenForGame",
            data: game
        });
    },
    getHotKeys(){
        window.chrome.webview.postMessage({
            action: "getHotKeys"
        });
    },
    getUserSettings(){
        window.chrome.webview.postMessage({
            action: "getUserSettings"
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
    getDetectedWallpaperInfo(){
        window.chrome.webview.postMessage({
            action: "getDetectedWallpaperInfo"
        });
    },
    setUserWallpaperSettings(settings){
        window.chrome.webview.postMessage({
            action: "setUserWallpaperSettings",
            data: settings
        });
    },
    selectDefaultWallpaper(){
        window.chrome.webview.postMessage({
            action: "selectDefaultWallpaper"
        });
    },
    selectLivelyExe(){
        window.chrome.webview.postMessage({
            action: "selectLivelyExe"
        });
    },
    startHotKeyCapture(){
        window.chrome.webview.postMessage({
            action: "startHotKeyCapture"
        });
    },
    cancelHotKeyCapture(){
        window.chrome.webview.postMessage({
            action: "cancelHotKeyCapture"
        });
    },
    saveHotKey(hotKey){
        window.chrome.webview.postMessage({
            action: "saveHotKey",
            data: hotKey
        });
    },
    deleteHotKey(hotKey){
        window.chrome.webview.postMessage({
            action: "deleteHotKey",
            data: hotKey
        });
    },
    setScreenForGame(game){
        window.chrome.webview.postMessage({
            action: "setScreenForGame",
            data: game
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
            case "getAudioDevices":
                handleAudioDevices(response.data);
                break;
            case "gameImageChanged":
                handleChangedGameImage(response.data.SerializedGameName, response.data.GameImage);
                break;
            case "gameImageNotFound":
                alert(`Kein passendes Bild für "${response.data.GameName}" im Pictures-Ordner gefunden.`);
                break;
            case "getScreens":
                handleScreens(response.data);
                break;
            case "getScreenForGame":
                openSelectWallpaperScreenModal(response.data);
                break;
            case "getHotKeys":
                hotKeys = response.data;
                handleHotKeys();
                break;
            case "getUserSettings":
                handleUserSettings(response.data);
                break;
            case "getDetectedWallpaperInfo":
                detectedWallpaperInfo = response.data;
                handleDetectedWallpaperInfo(detectedWallpaperInfo);
                break;
            case "hotKeyCaptured":
                handleHotKeyCaptured(response.data);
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
api.getScreens();
api.getHotKeys();
api.getUserSettings();
api.getDetectedWallpaperInfo();