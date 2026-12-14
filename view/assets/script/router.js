window.currentPage = null;
let pageRequestSequence = 0;

async function loadPage(page) 
{
    const requestSequence = ++pageRequestSequence;
    const response = await fetch(`pages/${page}.html`);
    if (!response.ok) throw new Error(`Could not load page ${page}: ${response.status}`);
    const html = await response.text();
    if (requestSequence !== pageRequestSequence) return;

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
    handleAudioDevices(audioDevices);
    handleUserSettings(userSettings);
    handleDynamicAudioSettings(dynamicAudioSettings);
    window.currentPage = page;
    window.dispatchEvent(new CustomEvent("page-loaded", { detail: { page } }));
}

async function loadSidebar()
{
    const response = await fetch("components/sidebar.html");
    const html = await response.text();

    document.getElementById("sidebar").innerHTML = html;
}

let isDarkMode = window.matchMedia && window.matchMedia('(prefers-color-scheme: dark)').matches;
if(!isDarkMode)
{
    document.body.classList.add("light");
}