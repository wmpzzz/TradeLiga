(() => {
    const history = document.getElementById("messages");
    if (!history) return;
    history.scrollTop = history.scrollHeight;
    const url = history.dataset.refreshUrl;
    if (!url) return;
    let previous;
    async function refresh() {
        try {
            if (!document.hidden) {
                const response = await fetch(url, { cache: "no-store" });
                if (response.redirected || [401, 403, 404].includes(response.status)) {
                    location.reload();
                    return;
                }
                if (response.ok) {
                    const html = await response.text();
                    if (html !== previous) {
                        const atEnd = history.scrollHeight - history.scrollTop - history.clientHeight < 60;
                        const oldState = history.querySelector("[data-ticket-state]")?.dataset.ticketState;
                        history.innerHTML = html;
                        const newState = history.querySelector("[data-ticket-state]")?.dataset.ticketState;
                        if (newState && oldState !== newState) {
                            if (newState === "Closed") { location.reload(); return; }
                            const status = document.getElementById("ticket-status");
                            if (status) status.textContent = history.querySelector("[data-ticket-state]").textContent;
                        }
                        if (atEnd) history.scrollTop = history.scrollHeight;
                        previous = html;
                    }
                }
            }
        } catch { /* Retry after a temporary network failure. */ }
        setTimeout(refresh, 5000);
    }
    setTimeout(refresh, 5000);
})();
