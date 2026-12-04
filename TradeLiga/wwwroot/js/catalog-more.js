(() => {
    const results = document.getElementById("catalog-results");
    const more = results?.querySelector("[data-load-more]");
    if (!more) return;

    const grid = results.querySelector(".lot-grid");
    const status = document.getElementById("catalog-load-status");
    const shown = new Set(Array.from(grid.children, card => card.href));
    let loading = false;

    more.addEventListener("click", async event => {
        if (event.ctrlKey || event.metaKey || event.shiftKey || event.altKey) return;
        event.preventDefault();
        if (loading) return;
        loading = true;
        more.setAttribute("aria-disabled", "true");
        more.textContent = "Загрузка…";
        status.textContent = "";
        try {
            const url = new URL(more.href);
            url.searchParams.set("fragment", "true");
            const response = await fetch(url);
            if (!response.ok) throw new Error("Catalogue request failed");
            const doc = new DOMParser().parseFromString(await response.text(), "text/html");
            const batch = doc.querySelector("#catalog-results .lot-grid");
            if (!batch) throw new Error("Catalogue grid missing");

            const cards = Array.from(batch.children).filter(card => !shown.has(card.href));
            for (const card of cards) shown.add(card.href);
            grid.append(...cards);
            if (document.activeElement === more) cards[0]?.focus({ preventScroll: true });

            const next = doc.querySelector("[data-load-more]");
            if (next) more.href = next.getAttribute("href");
            else more.parentElement.remove();
            status.classList.add("visually-hidden");
            status.textContent = next ? `Добавлено лотов: ${cards.length}.` : "Все лоты показаны.";
        } catch {
            status.classList.remove("visually-hidden");
            status.textContent = "Не удалось загрузить лоты. Попробуйте ещё раз.";
        } finally {
            more.textContent = "Показать ещё";
            more.removeAttribute("aria-disabled");
            loading = false;
        }
    });
})();
