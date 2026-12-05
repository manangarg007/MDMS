const zoneStatusDialog = document.querySelector("[data-zone-status-dialog], [data-management-status-dialog]");
if (zoneStatusDialog instanceof HTMLDialogElement && typeof zoneStatusDialog.showModal === "function") {
    zoneStatusDialog.removeAttribute("open");
    zoneStatusDialog.showModal();
    zoneStatusDialog.addEventListener("cancel", (event) => {
        event.preventDefault();
        zoneStatusDialog.querySelector("a[href]")?.click();
    });
}

document.addEventListener("submit", (event) => {
    const form = event.target;
    if (!(form instanceof HTMLFormElement) || !form.matches("[data-zone-write], [data-management-write]") || event.defaultPrevented) return;
    if (form.getAttribute("aria-busy") === "true") {
        event.preventDefault();
        return;
    }
    form.setAttribute("aria-busy", "true");
    for (const button of form.querySelectorAll('button[type="submit"]')) {
        button.disabled = true;
        button.dataset.originalLabel = button.textContent;
        button.textContent = "Saving…";
    }
});

window.addEventListener("pageshow", () => {
    for (const form of document.querySelectorAll("form[data-zone-write], form[data-management-write]")) {
        form.removeAttribute("aria-busy");
        for (const button of form.querySelectorAll("button[data-original-label]")) {
            button.disabled = false;
            button.textContent = button.dataset.originalLabel;
            delete button.dataset.originalLabel;
        }
    }
});
