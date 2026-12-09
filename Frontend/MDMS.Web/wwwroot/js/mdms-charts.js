(() => {
    const chartInstances = new Map();
    const root = document.documentElement;

    const cssColor = (name, fallback) =>
        getComputedStyle(root).getPropertyValue(name).trim() || fallback;

    const palette = () => [
        cssColor("--chart-1", "transparent"),
        cssColor("--chart-2", "transparent"),
        cssColor("--chart-3", "transparent"),
        cssColor("--chart-4", "transparent"),
        cssColor("--chart-5", "transparent"),
        cssColor("--chart-6", "transparent")
    ];

    const alphaColor = (color, alpha = "26") => /^#[\da-f]{6}$/i.test(color) ? `${color}${alpha}` : color;

    const resolveCanvas = (canvasOrId) => typeof canvasOrId === "string"
        ? document.getElementById(canvasOrId)
        : canvasOrId;

    const chartType = (kind) => kind === "donut" ? "doughnut" : "bar" === kind || "groupedbar" === kind ? "bar" : "line";

    const applyTheme = (chart, kind) => {
        const colors = palette();
        const text = cssColor("--text-primary", "transparent");
        const muted = cssColor("--text-muted", "transparent");
        const border = cssColor("--border-subtle", "transparent");
        const surface = cssColor("--bg-surface", "transparent");

        chart.options.color = text;
        if (chart.options.plugins?.legend?.labels) {
            chart.options.plugins.legend.labels.color = muted;
        }
        if (chart.options.plugins?.tooltip) {
            chart.options.plugins.tooltip.backgroundColor = cssColor("--bg-elevated", surface);
            chart.options.plugins.tooltip.titleColor = text;
            chart.options.plugins.tooltip.bodyColor = muted;
            chart.options.plugins.tooltip.borderColor = border;
        }
        if (chart.options.scales) {
            for (const scale of Object.values(chart.options.scales)) {
                if (scale.ticks) scale.ticks.color = muted;
                if (scale.grid) scale.grid.color = border;
            }
        }

        const isMultiLine = kind === "line" && chart.data.datasets.length > 1;
        chart.data.datasets.forEach((dataset, index) => {
            const color = colors[index % colors.length];
            if (kind === "donut") {
                const count = dataset.data?.length ?? colors.length;
                dataset.backgroundColor = Array.from({ length: count }, (_, colorIndex) => colors[colorIndex % colors.length]);
                dataset.borderColor = surface;
                dataset.borderWidth = 3;
            } else {
                dataset.borderColor = color;
                dataset.backgroundColor = kind === "line" ? alphaColor(color, "1f") : color;
                if (kind === "line") {
                    dataset.borderWidth = 2;
                    dataset.tension = 0.32;
                    dataset.pointRadius = 0;
                    dataset.pointHoverRadius = 4;
                    dataset.pointHitRadius = 12;
                    dataset.fill = !isMultiLine;
                }
                if (kind === "bar" || kind === "groupedbar") {
                    dataset.borderRadius = 6;
                    dataset.borderSkipped = false;
                    dataset.maxBarThickness = 48;
                }
            }
        });
    };

    const defaultOptions = (kind) => {
        const text = cssColor("--text-primary", "transparent");
        const muted = cssColor("--text-muted", "transparent");
        const border = cssColor("--border-subtle", "transparent");
        const elevated = cssColor("--bg-elevated", "transparent");
        const isDonut = kind === "donut";
        const isBar = kind === "bar" || kind === "groupedbar";
        const reducedMotion = window.matchMedia?.("(prefers-reduced-motion: reduce)").matches;
        const maxTicks = window.innerWidth < 640 ? 5 : 8;

        return {
            responsive: true,
            maintainAspectRatio: false,
            animation: reducedMotion ? false : undefined,
            color: text,
            interaction: { mode: "index", intersect: false },
            elements: isBar ? { bar: { borderRadius: 6, borderSkipped: false } } : undefined,
            plugins: {
                legend: {
                    display: true,
                    position: isDonut ? "bottom" : "top",
                    labels: { color: muted, usePointStyle: true, boxWidth: 8, padding: 16 }
                },
                tooltip: {
                    backgroundColor: elevated,
                    titleColor: text,
                    bodyColor: muted,
                    borderColor: border,
                    borderWidth: 1,
                    padding: 10,
                    cornerRadius: 8
                }
            },
            scales: isDonut ? {} : {
                x: {
                    stacked: false,
                    border: { display: false },
                    ticks: { color: muted, maxRotation: 0, autoSkip: true, maxTicksLimit: maxTicks },
                    grid: { display: false, color: border }
                },
                y: {
                    stacked: false,
                    beginAtZero: true,
                    border: { display: false, dash: [4, 4] },
                    ticks: {
                        color: muted,
                        callback(value) {
                            const numeric = Number(value);
                            return Number.isFinite(numeric)
                                ? new Intl.NumberFormat(
                                    document.documentElement.lang?.startsWith("hi") ? "hi-IN" : "en-IN",
                                    { maximumFractionDigits: 1 }
                                ).format(numeric)
                                : value;
                        }
                    },
                    grid: { color: border }
                }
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
            const chartCard = canvas.closest(".component-chart-card");
            const errorMessage = chartCard?.querySelector("[data-chart-error]");
            if (!window.Chart) {
                if (errorMessage instanceof HTMLElement) errorMessage.hidden = false;
                canvas.setAttribute("aria-hidden", "true");
                return;
            }
            try {
                const data = JSON.parse(canvas.dataset.chartConfig || "{}");
                const kind = canvas.dataset.chartKind || "line";
                createOrUpdate(canvas, kind, data);
                if (errorMessage instanceof HTMLElement) errorMessage.hidden = true;
                canvas.removeAttribute("aria-hidden");
            } catch {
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
