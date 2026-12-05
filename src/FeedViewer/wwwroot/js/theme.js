(() => {
    let mode = "system";
    try {
        const storage = window.localStorage;
        const themeKey = "fluentui-blazor:theme-settings";
        let theme = storage.getItem(themeKey);

        if (theme) {
            const settings = JSON.parse(theme);
            if (settings.mode === "dark" || settings.mode === "light") {
                mode = settings.mode;
            } else {
                mode = window.matchMedia("(prefers-color-scheme: dark)").matches ? "dark" : "light";
            }
        } else {
            mode = window.matchMedia("(prefers-color-scheme: dark)").matches ? "dark" : "light";
        }
    } catch (error) {
        console.warn("Could not read Fluent UI theme settings before startup.", error);
    }

    if (mode === "system") {
        mode = window.matchMedia("(prefers-color-scheme: dark)").matches ? "dark" : "light";
    }
    document.documentElement.dataset.themeMode = mode;
    document.documentElement.style.colorScheme = mode;
})();
