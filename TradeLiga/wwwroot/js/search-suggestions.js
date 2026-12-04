(() => {
    const form = document.querySelector("form[data-suggestions]");
    if (!form) return;
    const field = form.elements.q;
    const clear = form.querySelector(".search-clear");
    const panel = form.querySelector(".search-panel");
    const items = panel.querySelector("[data-search-items]");
    let timer;
    let pending;

    function close() {
        clearTimeout(timer);
        pending?.abort();
        panel.hidden = true;
        items.replaceChildren();
    }

    function update() {
        close();
        clear.hidden = !field.value;
        const term = field.value.trim();
        if (!term || term.length > 200) return;
        const url = new URL(form.dataset.suggestions, location.href);
        url.search = new URLSearchParams(new FormData(form)).toString();
        timer = setTimeout(async () => {
            const request = new AbortController();
            pending = request;
            try {
                const response = await fetch(url, { signal: request.signal });
                if (!response.ok) throw new Error("Search unavailable");
                const html = await response.text();
                if (request.signal.aborted) return;
                items.innerHTML = html;
            } catch {
                if (request.signal.aborted) return;
                items.textContent = "Подсказки временно недоступны.";
            }
            panel.hidden = false;
        }, 180);
    }

    clear.hidden = !field.value;
    clear.addEventListener("click", () => {
        field.value = "";
        field.focus();
        update();
    });
    field.addEventListener("input", update);
    function openIfHidden() {
        if (panel.hidden) update();
    }
    field.addEventListener("focus", openIfHidden);
    field.addEventListener("click", openIfHidden);
    form.addEventListener("keydown", event => {
        if (event.key === "Escape") {
            field.focus();
            close();
            return;
        }
        if (panel.hidden || !["ArrowDown", "ArrowUp"].includes(event.key)) return;
        const entries = Array.from(panel.querySelectorAll("a, button"));
        const index = entries.indexOf(document.activeElement);
        const next = index + (event.key === "ArrowDown" ? 1 : -1);
        event.preventDefault();
        if (next < 0) field.focus();
        else entries[Math.min(next, entries.length - 1)].focus();
    });
    form.addEventListener("focusout", event => {
        if (!form.contains(event.relatedTarget)) close();
    });
    document.addEventListener("pointerdown", event => {
        if (!form.contains(event.target)) close();
    });
    window.addEventListener("pagehide", close);
})();
