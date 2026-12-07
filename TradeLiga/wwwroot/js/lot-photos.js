for (const picker of document.querySelectorAll("[data-photo-picker]")) {
    if (typeof DataTransfer !== "function") continue;
    const input = picker.querySelector('input[type="file"]');
    const status = picker.querySelector("[data-photo-status]");
    const list = picker.querySelector("[data-photo-list]");
    const existing = Number(picker.dataset.existing);
    const capacity = Number(picker.dataset.limit) - existing;
    const maxBytes = Number(picker.dataset.maxBytes);
    const selected = [];

    function syncFiles() {
        const transfer = new DataTransfer();
        for (const item of selected) transfer.items.add(item.file);
        input.files = transfer.files;
    }

    function draw() {
        list.replaceChildren();
        for (const [index, item] of selected.entries()) {
            const row = document.createElement("li");
            const image = document.createElement("img");
            image.src = item.url;
            image.alt = "";
            const title = document.createElement("span");
            const position = existing + index + 1;
            title.textContent = (position === 1 ? "Обложка" : "Фото " + position) + " · " + item.file.name;
            const actions = document.createElement("div");
            for (const [action, label, disabled] of [
                ["earlier", "Раньше", index === 0],
                ["later", "Позже", index === selected.length - 1],
                ["remove", "Убрать", false]
            ]) {
                const button = document.createElement("button");
                button.type = "button";
                button.className = "btn btn-sm btn-outline-secondary";
                button.dataset.action = action;
                button.textContent = label;
                button.disabled = disabled;
                button.setAttribute("aria-label", label + ": " + item.file.name);
                actions.append(button);
            }
            row.append(image, title, actions);
            list.append(row);
        }
    }

    function selectFiles(files) {
        let error = "";
        for (const file of files) {
            if (!file.size || file.size > maxBytes) error = "Файл должен быть непустым и весить до 5 МБ.";
            else if (!["image/jpeg", "image/png", "image/webp"].includes(file.type.toLowerCase()) &&
                     !/\.(jpe?g|png|webp)$/i.test(file.name)) error = "Выберите JPG, PNG или WebP.";
            if (error) {
                error = file.name + ": " + error;
                break;
            }
        }
        if (!error && files.length + selected.length > capacity)
            error = "Доступно мест: " + (capacity - selected.length) + ".";
        if (!error) {
            for (const file of files) selected.push({ file, url: URL.createObjectURL(file) });
            draw();
        }
        syncFiles();
        status.textContent = error ? error + " Новые файлы не добавлены." : "Выбрано изображений: " + selected.length + ".";
    }

    input.addEventListener("change", () => selectFiles(Array.from(input.files)));
    if (input.files.length) selectFiles(Array.from(input.files));

    list.addEventListener("click", event => {
        const button = event.target.closest("button[data-action]");
        if (!button) return;
        const index = Array.from(list.children).indexOf(button.closest("li"));
        const action = button.dataset.action;
        const [item] = selected.splice(index, 1);
        let next = index;
        if (action === "remove") {
            URL.revokeObjectURL(item.url);
            next = Math.min(index, selected.length - 1);
            status.textContent = "Убрано: " + item.file.name + ".";
        } else {
            next += action === "earlier" ? -1 : 1;
            selected.splice(next, 0, item);
            status.textContent = item.file.name + " — фото " + (existing + next + 1) + ".";
        }
        syncFiles();
        draw();
        const row = list.children[next];
        (row?.querySelector('[data-action="' + action + '"]:enabled') ?? row?.querySelector("button:enabled") ?? input).focus();
    });
}
