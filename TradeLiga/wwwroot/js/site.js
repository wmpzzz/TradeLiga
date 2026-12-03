(() => {
    const key = "tradeliga-theme";
    const system = window.matchMedia("(prefers-color-scheme: dark)");
    let preference;
    try {
        preference = localStorage.getItem(key);
    } catch { /* Storage can be disabled in the browser. */ }

    function applyTheme() {
        const dark = preference === "dark" || (preference !== "light" && system.matches);
        document.documentElement.dataset.bsTheme = dark ? "dark" : "light";
        const button = document.getElementById("theme-toggle");
        if (button) {
            button.setAttribute("aria-pressed", String(dark));
            button.title = dark ? "Включить светлую тему" : "Включить тёмную тему";
        }
    }

    applyTheme();
    system.addEventListener("change", applyTheme);
    window.addEventListener("storage", event => {
        if (event.key === key || event.key === null) {
            preference = event.newValue;
            applyTheme();
        }
    });
    document.addEventListener("DOMContentLoaded", () => {
        const button = document.getElementById("theme-toggle");
        applyTheme();
        button.hidden = false;
        button.addEventListener("click", () => {
            preference = document.documentElement.dataset.bsTheme === "dark" ? "light" : "dark";
            applyTheme();
            try {
                localStorage.setItem(key, preference);
            } catch { /* Keep the choice for the current page. */ }
        });
    });
})();
