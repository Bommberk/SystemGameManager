function createGameList(gameArray = null)
{
    const gameList = document.getElementById("gamelist");
    gameList.innerHTML = "";
    (gameArray ?? games).forEach(game => {
        if(game.IsRemovedFromView) return;
        const hasOwnGameImage = Boolean(game.GameImage) && !isGameImageUrl(game.GameImage);
        const gameCard = document.createElement("div");
        gameCard.className = "game card";
        gameCard.innerHTML = `
            <img src="${getGameImageUrl(game.GameImage)}" alt="${game.Name} image" onerror="this.src='../assets/images/noimagefound.png';" onclick="selectGame('${game.SerializedGameName}')">
            <input type="checkbox" name="select${game.SerializedGameName}" class="game-checkbox" data-game-name="${game.SerializedGameName}" onchange="selectGame('${game.SerializedGameName}')" ${selectedGames.has(game.SerializedGameName) ? "checked" : ""}>
            <div class="game-menu">
                <i class="fa-solid fa-ellipsis-vertical" role="button" onclick="toggleGameMenuPopup('gameMenuPopup-${game.SerializedGameName}')"></i>
                <div class="popup" id="gameMenuPopup-${game.SerializedGameName}">
                    <ul>
                        <li role="button" onclick="launchGame('${game.SerializedGameName}')">
                            <i class="fa-solid fa-play"></i>
                            <span>Starten</span>
                        </li>
                        <li role="button" onclick="startChangeGameImageProzess('${game.SerializedGameName}')">
                            <i class="fa-solid fa-gear"></i>
                            <span>Bild ändern</span>
                        </li>
                        ${hasOwnGameImage
                            ? `<li role="button" onclick="removeGameImage('${game.SerializedGameName}')">
                                <i class="fa-solid fa-eraser"></i>
                                <span>Eigenes Bild entfernen</span>
                            </li>`
                            : `<li role="button" onclick="findGameImageOnPc('${game.SerializedGameName}')">
                                <i class="fa-solid fa-magnifying-glass"></i>
                                <span>Automatische Bildersuche</span>
                            </li>`}
                        <li role="button" onclick="startOpenWallpaperScreenModal('${game.SerializedGameName}')">
                            <i class="fa-solid fa-display"></i>
                            <span>Wallpaper Bildschirm wählen</span>
                        </li>
                        <li role="button" onclick="openInstallFolder('${game.SerializedGameName}')">
                            <i class="fa-solid fa-folder-open"></i>
                            <span>Ordner öffnen</span>
                        </li>
                        <li role="button" onclick="removeGameFromView('${game.SerializedGameName}')" class="warning">
                            <i class="fa-solid fa-trash"></i>
                            <span>Spiel entfernen</span>
                        </li>
                    </ul>
                </div>
                <div class="modal select-wallpaper-scree-modal" id="select-wallpaper-screen-modal-${game.SerializedGameName}">
                    <h3 class="modal-title">Wähle den Bildschirm für das Live-Wallpaper</h3>
                    <div class="wallpaper-screens" id="wallpaper-screens-${game.SerializedGameName}">

                    </div>
                    <i class="fa-solid fa-x close-modal" role="button" onclick="closeSelectWallpaperScreenModal('${game.SerializedGameName}')"></i>
                </div>
            </div>
            <div class="infos">
                <h3>${game.Name}</h3>
                <p>Installationspfad:</p>
                <span id="installPath">${game.InstallFolderPath}</span>
                <p>Volume:</p>
                <span id="volume">Game: ${game.GameVolumePercent ?? 0}% | Music: ${game.MusicVolumePercent ?? 0}%</span>
                <p>Audio Output</p>
                <span id="audioOutput">${game.AudioOutputDevice ?? "N/A"}</span>
            </div>
        `;
        gameList.appendChild(gameCard);
    });
}

function getGameImageUrl(imagePath)
{
    if (!imagePath) {
        return "../assets/images/noimagefound.png";
    }

    if (isGameImageUrl(imagePath)) {
        return imagePath;
    }

    if (/^(?:[a-zA-Z]:[\\/]|\\\\)/.test(imagePath)) {
        return `https://local-image/${encodeURIComponent(imagePath)}`;
    }

    return imagePath;
}

function isGameImageUrl(imagePath)
{
    return /^https?:\/\//i.test(imagePath ?? "");
}


let selectedGames = new Set();
function selectGame(gameName) {
    if (selectedGames.has(gameName)) {
        selectedGames.delete(gameName);
    } else {
        selectedGames.add(gameName);
    }
    document.querySelector("input[data-game-name='" + gameName + "']").checked = selectedGames.has(gameName);
    
    if(selectedGames.size > 0)
    {
        document.getElementById("selectAllGamesButton").textContent = "Alle abwählen";
    } else {
        document.getElementById("selectAllGamesButton").textContent = "Alle auswählen";
    }
}
function selectAllGames()
{
    if(selectedGames.size > 0){
        selectedGames.clear();
        document.querySelectorAll(".game-checkbox").forEach(checkbox => {
            checkbox.checked = false;
        });
        document.getElementById("selectAllGamesButton").textContent = "Alle auswählen";
    } else {
        games.forEach(game => {
            if(!game.IsRemovedFromView)
                selectGame(game.SerializedGameName);
        });
    }
}
function reverseSelection()
{
    games.filter(game => !game.IsRemovedFromView).forEach(game => {
        console.log(selectedGames);
        if (selectedGames.has(game.SerializedGameName)) {
            selectedGames.delete(game.SerializedGameName);
            document.querySelector("input[data-game-name='" + game.SerializedGameName + "']").checked = false;
        } else {
            selectedGames.add(game.SerializedGameName);
            document.querySelector("input[data-game-name='" + game.SerializedGameName + "']").checked = true;
        }
    });
}

function saveSelectedGamesAudioOutputDevice()
{
    const audioOutputDevice = document.getElementById("audioOutputDevice").value;
    selectedGames.forEach(gameName => {
        setGameAudio(gameName, null, null, audioOutputDevice);
    });

    api.setGames(games);
    refreshGameList();
}
function saveSelectedGamesGameVolume()
{
    const gameVolume = parseInt(document.getElementById("gameVolumeSlider").value);
    selectedGames.forEach(gameName => {
        setGameAudio(gameName, gameVolume, null, null);
    });

    api.setGames(games);
    refreshGameList();
}
function saveSelectedGamesMusicVolume()
{
    const musicVolume = parseInt(document.getElementById("musicVolumeSlider").value);
    selectedGames.forEach(gameName => {
        setGameAudio(gameName, null, musicVolume, null);
    });

    api.setGames(games);
    refreshGameList();
}
function refreshGameList()
{
    document.getElementById("selectAllGamesButton").textContent = selectedGames.size > 0 ? "Alle abwählen" : "Alle auswählen";
    filterGames(document.getElementById("searchGame").value);
}
function setGameAudio(gameName, gameVolume = null, musicVolume = null, audioOutputDevice = null) 
{
    games.forEach(game => {
        if (game.SerializedGameName === gameName) {
            if (gameVolume !== null) {
                game.GameVolumePercent = gameVolume;
            }
            if (musicVolume !== null) {
                game.MusicVolumePercent = musicVolume;
            }
            if (audioOutputDevice !== null) {
                game.AudioOutputDevice = audioOutputDevice;
            }
        }
    });
}
function setGameImage(gameName, imagePath) 
{
    games.forEach(game => {
        if (game.SerializedGameName === gameName) {
            game.GameImage = imagePath;
        }
    });
}

function filterGames(searchTerm)
{
    let filter = document.getElementById("selectFilter").value;
    const lowerCaseSearchTerm = searchTerm.toLowerCase();
    const filteredGames = games.filter(game => {
        if (filter === "name") {
            return game.Name.toLowerCase().includes(lowerCaseSearchTerm);
        } else if (filter === "installpath") {
            return game.InstallFolderPath.toLowerCase().includes(lowerCaseSearchTerm);
        } else if (filter === "audioDevice") {
            return (game.AudioOutputDevice ?? "N/A").toLowerCase().includes(lowerCaseSearchTerm);
        }
        return false;
    });

    createGameList(filteredGames);
    if(filteredGames.length !== games.length){
        document.getElementById("gameAmountAfterFilter").textContent = `(${filteredGames.length})`;
    }else{
        document.getElementById("gameAmountAfterFilter").textContent = "";
    }
}


let currentPopup = null;
let previousPopup = null;
let isActivatedPopup = false;
document.addEventListener("click", function(event) {
    if(!isActivatedPopup){
        const popups = document.querySelectorAll(".popup.active");
        popups.forEach(popup => {
            popup.classList.remove("active");
        });
    }else{
        isActivatedPopup = false;
    }
});

function toggleGameMenuPopup(popupId)
{
    const popup = document.getElementById(popupId);
    if (currentPopup && currentPopup !== popup) {
        currentPopup.classList.remove("active");
        previousPopup = currentPopup;
    }
    popup.classList.toggle("active");
    currentPopup = popup;
    isActivatedPopup = true;
}
function launchGame(gameName)
{

    alert("Launching game: " + getGameBySerializedName(gameName).Name);
    alert("This feature is not yet implemented.");
}
function openInstallFolder(gameName)
{
    alert("Opening install folder for game: " + getGameBySerializedName(gameName).Name);
    alert("This feature is not yet implemented.");
}
function removeGameFromView(gameName)
{
    const game = getGameBySerializedName(gameName);
    const confirmRemove = confirm("Removing game: " + game.Name + "\nWarning: This action cannot be undone!");
    if (confirmRemove) {
        game.IsRemovedFromView = true;
        api.removeGameFromView(game);
        handleGames();
    }
}
function startChangeGameImageProzess(gameName)
{
    api.changeGameImage(getGameBySerializedName(gameName));
}
function removeGameImage(gameName)
{
    api.removeGameImage(getGameBySerializedName(gameName));
}
function findGameImageOnPc(gameName)
{
    api.findGameImageOnPc(getGameBySerializedName(gameName));
}
function handleChangedGameImage(gameName, imagePath)
{
    setGameImage(gameName, imagePath);
    handleGames();
}

function openSelectWallpaperScreenModal(data)
{
    console.log(data);
    const serializedGameName = data.SerializedGameName;
    const screenNumber = data.ScreenNumber;
    console.log(screenNumber);
    const screens = getScreens();
    const modal = document.getElementById(`select-wallpaper-screen-modal-${serializedGameName}`);
    modal.classList.add("active");
    const wallpaperScreensContainer = document.getElementById(`wallpaper-screens-${serializedGameName}`);
    wallpaperScreensContainer.innerHTML = "";
    wallpaperScreensContainer.innerHTML = screens.map((screen, index) => `
        <span class="screen ${index + 1 == screenNumber ? 'active' : ''}" id="screen-${index + 1}" onclick="setScreenForGame(${index + 1}, '${serializedGameName}')" >${index + 1}</span>
    `).join("");
}
function closeSelectWallpaperScreenModal(serializedGameName)
{
    const modal = document.querySelector(`#select-wallpaper-screen-modal-${serializedGameName}`);
    console.log(modal);
    modal.classList.remove("active");
}
function setScreenForGame(screenNumber, serializedGameName)
{
    const game = getGameBySerializedName(serializedGameName);
    game.LivelyWallpaperScreen = screenNumber;
    api.setScreenForGame(game);
    closeSelectWallpaperScreenModal(serializedGameName);
}