(() => {
    const messages = document.getElementById("messages");
    const url = messages?.dataset.refreshUrl;
    if (!url) return;
    let lastResponse;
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
                    if (html !== lastResponse) messages.innerHTML = html;
                    lastResponse = html;
                }
            }
        } catch {
            // Retry when the connection becomes available.
        }
        setTimeout(refresh, 5000);
    }
    setTimeout(refresh, 5000);
})();
