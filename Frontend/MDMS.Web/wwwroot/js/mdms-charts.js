(() => {
    const chartInstances = new Map();
    const root = document.documentElement;

    const cssColor = (name, fallback) =>
        getComputedStyle(root).getPropertyValue(name).trim() || fallback;

    const palette = () => [
        cssColor("--app-accent", "#2366d1"),
        cssColor("--status-active", "#16834a"),
        cssColor("--status-warning", "#a15c00"),
        cssColor("--status-critical", "#bd3434"),
        cssColor("--status-paid", "#087e8b"),
        cssColor("--status-deactivated", "#667085")
    ];

    const alphaColor = (color, alpha = "26") => /^#[\da-f]{6}$/i.test(color) ? `${color}${alpha}` : color;

    const resolveCanvas = (canvasOrId) => typeof canvasOrId === "string"
        ? document.getElementById(canvasOrId)
        : canvasOrId;

    const chartType = (kind) => kind === "donut" ? "doughnut" : "bar" === kind || "groupedbar" === kind ? "bar" : "line";

    const applyTheme = (chart, kind) => {
        const colors = palette();
        const text = cssColor("--app-text", "#182230");
        const muted = cssColor("--app-muted", "#667085");
        const border = cssColor("--app-border", "#e5eaf1");
        const surface = cssColor("--app-surface", "#ffffff");

        chart.options.color = text;
        if (chart.options.plugins?.legend?.labels) {
            chart.options.plugins.legend.labels.color = muted;
        }
        if (chart.options.scales) {
            for (const scale of Object.values(chart.options.scales)) {
                if (scale.ticks) scale.ticks.color = muted;
                if (scale.grid) scale.grid.color = border;
            }
        }

        chart.data.datasets.forEach((dataset, index) => {
            const color = colors[index % colors.length];
            if (kind === "donut") {
                const count = dataset.data?.length ?? colors.length;
                dataset.backgroundColor = Array.from({ length: count }, (_, colorIndex) => colors[colorIndex % colors.length]);
                dataset.borderColor = surface;
                dataset.borderWidth = 3;
            } else {
                dataset.borderColor = color;
                dataset.backgroundColor = kind === "line" ? alphaColor(color) : color;
            }
        });
    };

    const defaultOptions = (kind) => {
        const text = cssColor("--app-text", "#182230");
        const muted = cssColor("--app-muted", "#667085");
        const border = cssColor("--app-border", "#e5eaf1");
        const isDonut = kind === "donut";

        return {
            responsive: true,
            maintainAspectRatio: false,
            color: text,
            interaction: { mode: "index", intersect: false },
            plugins: {
                legend: {
                    display: true,
                    position: isDonut ? "bottom" : "top",
                    labels: { color: muted, usePointStyle: true, boxWidth: 8, padding: 16 }
                }
            },
            scales: isDonut ? {} : {
                x: { stacked: false, ticks: { color: muted }, grid: { display: false, color: border } },
                y: { stacked: false, beginAtZero: true, ticks: { color: muted }, grid: { color: border } }
            }
        };
    };

    const createOrUpdate = (canvasOrId, kind, data, options = {}) => {
        const canvas = resolveCanvas(canvasOrId);
        if (!canvas || !window.Chart) return null;

        const type = chartType(kind);
        const existing = chartInstances.get(canvas);
        const configOptions = { ...defaultOptions(kind), ...options };

        if (existing && existing.chart.config.type === type) {
            existing.kind = kind;
            existing.chart.data.labels = data.labels ?? [];
            existing.chart.data.datasets = (data.datasets ?? []).map(dataset => ({ ...dataset }));
            existing.chart.config.options = configOptions;
            applyTheme(existing.chart, kind);
            existing.chart.update();
            return existing.chart;
        }

        if (existing) {
            existing.chart.destroy();
            chartInstances.delete(canvas);
        }

        const chart = new window.Chart(canvas.getContext("2d"), {
            type,
            data: {
                labels: data.labels ?? [],
                datasets: (data.datasets ?? []).map(dataset => ({ ...dataset }))
            },
            options: configOptions
        });
        chartInstances.set(canvas, { chart, kind });
        applyTheme(chart, kind);
        chart.update("none");
        return chart;
    };

    const refreshTheme = () => {
        chartInstances.forEach(({ chart, kind }) => {
            applyTheme(chart, kind);
            chart.update("none");
        });
    };

    const helper = {
        createLine: (canvas, data, options) => createOrUpdate(canvas, "line", data, options),
        createBar: (canvas, data, options) => createOrUpdate(canvas, "bar", data, options),
        createGroupedBar: (canvas, data, options) => createOrUpdate(canvas, "groupedbar", data, options),
        createDonut: (canvas, data, options) => createOrUpdate(canvas, "donut", data, options),
        update(canvasOrId, data, options) {
            const canvas = resolveCanvas(canvasOrId);
            const existing = canvas && chartInstances.get(canvas);
            return existing ? createOrUpdate(canvas, existing.kind, data, options) : null;
        },
        destroy(canvasOrId) {
            const canvas = resolveCanvas(canvasOrId);
            const existing = canvas && chartInstances.get(canvas);
            if (existing) {
                existing.chart.destroy();
                chartInstances.delete(canvas);
            }
        },
        refreshTheme
    };

    window.MDMSCharts = helper;

    const initializeCharts = () => {
        document.querySelectorAll("canvas[data-mdms-chart]").forEach((canvas) => {
            try {
                const data = JSON.parse(canvas.dataset.chartConfig || "{}");
                const kind = canvas.dataset.chartKind || "line";
                createOrUpdate(canvas, kind, data);
            } catch {
                const chartCard = canvas.closest(".component-chart-card");
                const errorMessage = chartCard?.querySelector("[data-chart-error]");
                if (errorMessage instanceof HTMLElement) errorMessage.hidden = false;
                canvas.setAttribute("aria-hidden", "true");
            }
        });
    };

    if (document.readyState === "loading") {
        document.addEventListener("DOMContentLoaded", initializeCharts, { once: true });
    } else {
        initializeCharts();
    }

    new MutationObserver(refreshTheme).observe(root, {
        attributes: true,
        attributeFilter: ["data-bs-theme"]
    });
})();
