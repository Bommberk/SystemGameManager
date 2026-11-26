async function loadPage(page) 
{
    window.pluginUi?.unmount();
    const response = await fetch(`pages/${page}.html`);
    const html = await response.text();

    document.getElementById("page").innerHTML = html;
    updateActiveThemeButton();
    createCollapsableSections();
    let sidebarButton = "sidebar"+page.charAt(0).toUpperCase()+page.slice(1)+"Button";
    let previous = document.querySelector("#sidebar li.active");
    if (previous) {
        previous.classList.remove("active");
    }
    document.querySelector("#"+sidebarButton)?.classList.add("active");
    handleGames();
    handleLaunchers();
    handleUserSettings(userSettings);
    handleDetectedWallpaperInfo(detectedWallpaperInfo);
    if (page === "settings") {
        window.pluginUi?.loadSettingsComponents();
    }
}

async function loadSidebar()
{
    const response = await fetch("components/sidebar.html");
    const html = await response.text();

    document.getElementById("sidebar").innerHTML = html;
    window.pluginUi?.loadPages();
}

let isDarkMode = window.matchMedia && window.matchMedia('(prefers-color-scheme: dark)').matches;
if(!isDarkMode)
{
    document.body.classList.add("light");
}