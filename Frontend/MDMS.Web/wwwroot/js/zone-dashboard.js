(() => {
    const root = document.querySelector("[data-zone-dashboard]");
    if (!root) return;

    const loading = document.getElementById("zone-dashboard-loading");
    const loadError = document.getElementById("zone-dashboard-load-error");
    const loadErrorMessage = loadError?.querySelector("[data-zone-dashboard-error-message]");
    const content = document.getElementById("zone-dashboard-content");
    const chartStatus = document.getElementById("zone-consumption-chart-status");
    const chartStatusMessage = chartStatus?.querySelector("[data-zone-chart-status-message]");
    const chartRetry = chartStatus?.querySelector("[data-zone-consumption-retry]");
    const rangeToggle = root.querySelector("[data-time-range-toggle]");
    const chartId = "zone-consumption-chart";
    let selectedRange = root.dataset.initialRange || "week";
    let requestId = 0;
    let isReady = false;

    const setChartStatus = (state, message, canRetry = false) => {
        if (!chartStatus || !chartStatusMessage || !chartRetry) return;
        chartStatus.hidden = false;
        chartStatus.dataset.state = state;
        chartStatusMessage.textContent = message;
        chartRetry.hidden = !canRetry;
    };

    const clearChartStatus = () => {
        if (chartStatus) {
            chartStatus.hidden = true;
            delete chartStatus.dataset.state;
        }
    };

    const setRangeButtonsDisabled = (disabled) => {
        rangeToggle?.querySelectorAll("button[data-time-range]").forEach((button) => {
            button.disabled = disabled;
        });
    };

    const updateDashboard = (payload) => {
        const fields = {
            zoneName: payload.zoneName,
            zoneCode: payload.zoneCode,
            location: payload.location,
            today: payload.today
        };

        for (const [field, value] of Object.entries(fields)) {
            const element = root.querySelector(`[data-zone-dashboard-field="${field}"]`);
            if (element) element.textContent = value || "Not available";
        }

        const cards = root.querySelectorAll("#zone-dashboard-stat-cards .component-stat-card");
        if (!Array.isArray(payload.statCards) || payload.statCards.length !== cards.length) {
            throw new Error("The Backend returned an incomplete zone dashboard summary.");
        }

        payload.statCards.forEach((cardData, index) => {
            const card = cards[index];
            const value = card.querySelector(".component-stat-value");
            const hint = card.querySelector(".component-stat-hint");
            if (value) value.textContent = cardData.value || "Not available";
            if (hint) {
                hint.textContent = cardData.hint || "";
                hint.hidden = !cardData.hint;
            }
        });
    };

    const updateChart = (payload) => {
        if (!Array.isArray(payload.labels) ||
            !Array.isArray(payload.values) ||
            payload.labels.length !== payload.values.length ||
            !payload.values.every(value => typeof value === "number" && Number.isFinite(value))) {
            throw new Error("The Backend returned invalid zone consumption data.");
        }

        const chartData = {
            labels: payload.labels,
            datasets: [{ label: "Zone consumption (kWh)", data: payload.values }]
        };
        const chart = window.MDMSCharts?.update(chartId, chartData);
        if (!chart) throw new Error("The zone consumption chart could not be initialized.");

        if (payload.values.length === 0) {
            setChartStatus("empty", "No consumption data is available for this range.");
        } else {
            clearChartStatus();
        }
    };

    const showLoadError = (message) => {
        if (loading) loading.hidden = true;
        if (content) content.hidden = true;
        if (loadErrorMessage) loadErrorMessage.textContent = message;
        if (loadError) loadError.hidden = false;
    };

    const loadDashboard = async (range, initialLoad = false) => {
        selectedRange = range;
        const currentRequest = ++requestId;

        if (initialLoad) {
            if (loading) loading.hidden = false;
            if (loadError) loadError.hidden = true;
            if (content) content.hidden = true;
        } else {
            setRangeButtonsDisabled(true);
            setChartStatus("loading", "Loading zone consumption...");
        }

        try {
            const url = new URL(root.dataset.dataUrl, window.location.origin);
            url.searchParams.set("range", range);

            const response = await fetch(url.toString(), {
                headers: { Accept: "application/json" }
            });

            let payload = null;
            try {
                payload = await response.json();
            } catch {
                payload = null;
            }

            if (currentRequest !== requestId) return;

            if (!response.ok) {
                throw new Error(payload?.message || "The zone dashboard could not be loaded.");
            }

            if (!isReady) {
                if (loading) loading.hidden = true;
                if (loadError) loadError.hidden = true;
                if (content) content.hidden = false;
                isReady = true;
            }

            updateDashboard(payload);
            updateChart(payload);
        } catch (error) {
            if (currentRequest !== requestId) return;
            const message = error instanceof Error ? error.message : "The zone dashboard could not be loaded.";
            if (!isReady) {
                showLoadError(message);
            } else {
                setChartStatus("error", message, true);
            }
        } finally {
            if (currentRequest === requestId) {
                setRangeButtonsDisabled(false);
            }
        }
    };

    document.addEventListener("mdms:time-range-change", (event) => {
        if (event.detail?.toggleId !== "zone-consumption-range" || !event.detail?.range) return;
        loadDashboard(event.detail.range, !isReady);
    });

    loadError?.querySelector("[data-zone-dashboard-retry]")?.addEventListener("click", () => {
        loadDashboard(selectedRange, true);
    });

    chartRetry?.addEventListener("click", () => {
        loadDashboard(selectedRange, false);
    });

    loadDashboard(selectedRange, true);
})();
