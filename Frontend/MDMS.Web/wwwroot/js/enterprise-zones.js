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

const zoneLocationMap = document.getElementById("enterprise-zone-location-picker");
if (zoneLocationMap) {
    const latitudeInput = document.getElementById("Form_Latitude");
    const longitudeInput = document.getElementById("Form_Longitude");
    const status = document.getElementById("enterprise-zone-location-picker-status");
    const leafletCss = document.createElement("link");
    leafletCss.rel = "stylesheet";
    leafletCss.href = "https://unpkg.com/leaflet@1.9.4/dist/leaflet.css";
    leafletCss.dataset.mdmsZonePickerLeaflet = "true";
    document.head.append(leafletCss);

    const loadLeaflet = () => {
        if (window.L) return Promise.resolve(window.L);
        return new Promise((resolve, reject) => {
            const script = document.createElement("script");
            script.src = "https://unpkg.com/leaflet@1.9.4/dist/leaflet.js";
            script.async = true;
            const initError = zoneLocationMap.dataset.initError || "Map library did not initialize.";
            const loadError = zoneLocationMap.dataset.loadError || "The map could not be loaded. Check your network connection and try again.";
            script.onload = () => window.L ? resolve(window.L) : reject(new Error(initError));
            script.onerror = () => reject(new Error(loadError));
            document.head.append(script);
        });
    };

    loadLeaflet().then((L) => {
        const lat = Number(latitudeInput?.value);
        const lng = Number(longitudeInput?.value);
        const hasSelection = latitudeInput?.value !== "" && longitudeInput?.value !== ""
            && Number.isFinite(lat) && Number.isFinite(lng);
        const initialPosition = hasSelection ? [lat, lng] : [12.9716, 77.5946];
        const map = L.map(zoneLocationMap, { scrollWheelZoom: true }).setView(initialPosition, hasSelection ? 14 : 11);
        L.tileLayer("https://{s}.tile.openstreetmap.org/{z}/{x}/{y}.png", {
            maxZoom: 19,
            attribution: "&copy; OpenStreetMap contributors"
        }).addTo(map);

        let marker = hasSelection ? L.circleMarker(initialPosition, {
            radius: 9, color: getComputedStyle(document.documentElement).getPropertyValue('--accent-on').trim(), weight: 2, fillColor: getComputedStyle(document.documentElement).getPropertyValue('--accent').trim(), fillOpacity: 1
        }).addTo(map) : null;

        const selectedLabel = zoneLocationMap.dataset.selectedLabel || "Location selected. Click the map to move the marker.";
        const markedLabel = zoneLocationMap.dataset.markedLabel || "Current zone location is marked. Click the map to change it.";
        const updatedLabel = zoneLocationMap.dataset.updatedLabel || "Coordinates updated. Click the map or edit the fields to change the location.";
        const updateSelection = (point) => {
            const selectedLat = point.lat.toFixed(6);
            const selectedLng = point.lng.toFixed(6);
            latitudeInput.value = selectedLat;
            longitudeInput.value = selectedLng;
            status.textContent = selectedLabel;
            if (!marker) {
                marker = L.circleMarker(point, {
                    radius: 9, color: getComputedStyle(document.documentElement).getPropertyValue('--accent-on').trim(), weight: 2, fillColor: getComputedStyle(document.documentElement).getPropertyValue('--accent').trim(), fillOpacity: 1
                }).addTo(map);
            } else {
                marker.setLatLng(point);
            }
        };

        if (hasSelection) status.textContent = markedLabel;
        map.on("click", (event) => updateSelection(event.latlng));
        const syncManualCoordinates = () => {
            const selectedLat = Number(latitudeInput.value);
            const selectedLng = Number(longitudeInput.value);
            if (latitudeInput.value.trim() === "" || longitudeInput.value.trim() === ""
                || !Number.isFinite(selectedLat) || !Number.isFinite(selectedLng)
                || selectedLat < -90 || selectedLat > 90 || selectedLng < -180 || selectedLng > 180) return;
            const point = [selectedLat, selectedLng];
            if (!marker) {
                marker = L.circleMarker(point, {
                    radius: 9, color: getComputedStyle(document.documentElement).getPropertyValue('--accent-on').trim(), weight: 2, fillColor: getComputedStyle(document.documentElement).getPropertyValue('--accent').trim(), fillOpacity: 1
                }).addTo(map);
            } else {
                marker.setLatLng(point);
            }
            map.panTo(point);
            status.textContent = updatedLabel;
        };
        latitudeInput.addEventListener("change", syncManualCoordinates);
        longitudeInput.addEventListener("change", syncManualCoordinates);
        requestAnimationFrame(() => map.invalidateSize());
    }).catch((error) => {
        status.textContent = error.message;
        status.classList.add("text-danger");
    });
}
