(() => {
    const root = document.querySelector("[data-end-user-dashboard]");
    if (!root) return;

    const loading = document.getElementById("dashboard-loading");
    const loadError = document.getElementById("dashboard-load-error");
    const loadErrorMessage = loadError?.querySelector("[data-dashboard-error-message]");
    const content = document.getElementById("dashboard-content");
    const chartStatus = document.getElementById("consumption-chart-status");
    const chartStatusMessage = chartStatus?.querySelector("[data-chart-status-message]");
    const chartRetry = chartStatus?.querySelector("[data-consumption-retry]");
    const rangeToggle = root.querySelector("[data-time-range-toggle]");
    const chartId = "end-user-consumption-chart";
    const text = key => root.dataset[`i18n${key}`] || "";
    let selectedRange = root.dataset.initialRange || "month";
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
            customerName: payload.customerName,
            today: payload.today,
            zoneName: payload.zoneName,
            lastSynced: payload.lastSynced,
            sourceMeterNumber: payload.sourceMeterNumber
        };

        for (const [field, value] of Object.entries(fields)) {
            const element = root.querySelector(`[data-dashboard-field="${field}"]`);
            if (element) element.textContent = value || text("NotAvailable");
        }

        const cards = root.querySelectorAll("#dashboard-stat-cards .component-stat-card");
        if (!Array.isArray(payload.statCards) || payload.statCards.length !== cards.length) {
            throw new Error(text("Incomplete"));
        }

        payload.statCards.forEach((cardData, index) => {
            const card = cards[index];
            const value = card.querySelector(".component-stat-value");
            const hint = card.querySelector(".component-stat-hint");
            if (value) value.textContent = cardData.value || text("NotAvailable");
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
            throw new Error(text("InvalidData"));
        }

        const chartData = {
            labels: payload.labels,
            datasets: [{ label: root.dataset.chartLabel || "Consumption (kWh)", data: payload.values }]
        };
        const chart = window.MDMSCharts?.update(chartId, chartData);
        if (!chart) throw new Error(text("ChartInit"));

        if (payload.values.length === 0) {
            setChartStatus("empty", text("EmptyChart"));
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
        const currentRequestId = ++requestId;

        if (!isReady || initialLoad) {
            if (loading) loading.hidden = false;
            if (content) content.hidden = true;
            if (loadError) loadError.hidden = true;
        } else {
            setChartStatus("loading", text("Loading"));
        }
        setRangeButtonsDisabled(true);

        try {
            const url = new URL(root.dataset.dataUrl, window.location.origin);
            url.searchParams.set("range", range);
            const response = await fetch(url, { headers: { Accept: "application/json" } });
            let payload;
            try {
                payload = await response.json();
            } catch {
                throw new Error(text("Response"));
            }
            if (!payload || typeof payload !== "object") {
                throw new Error(text("NoResponse"));
            }
            if (!response.ok) {
                throw new Error(payload.message || text("TheDashboardDataCouldNotBeLoaded"));
            }
            if (currentRequestId !== requestId) return;

            updateDashboard(payload);
            if (loading) loading.hidden = true;
            if (loadError) loadError.hidden = true;
            if (content) content.hidden = false;
            isReady = true;

            try {
                updateChart(payload);
            } catch (error) {
                setChartStatus("error", error.message || text("ChartUpdate"), true);
            }
        } catch (error) {
            if (currentRequestId !== requestId) return;
            const message = error instanceof TypeError
                ? text("ServiceError")
                : error.message || text("TheDashboardDataCouldNotBeLoaded");
            if (!isReady) {
                showLoadError(message);
            } else {
                setChartStatus("error", message, true);
            }
        } finally {
            if (currentRequestId === requestId) setRangeButtonsDisabled(false);
        }
    };

    document.addEventListener("mdms:time-range-change", (event) => {
        if (event.detail?.id !== rangeToggle?.dataset.timeRangeToggle) return;
        if (["day", "week", "month", "year"].includes(event.detail.range)) {
            loadDashboard(event.detail.range);
        }
    });

    root.querySelector("[data-dashboard-retry]")?.addEventListener("click", () => {
        loadDashboard(selectedRange, true);
    });
    chartRetry?.addEventListener("click", () => loadDashboard(selectedRange));

    loadDashboard(selectedRange, true);
})();
