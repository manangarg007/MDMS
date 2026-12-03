(() => {
    const themeKey = "mdms-theme";
    const themeButton = document.getElementById("themeToggle");

    const updateThemeButton = (theme) => {
        if (!themeButton) return;
        const isDark = theme === "dark";
        themeButton.setAttribute("aria-pressed", String(isDark));
        themeButton.setAttribute("aria-label", `Switch to ${isDark ? "light" : "dark"} theme`);
        themeButton.title = `Switch to ${isDark ? "light" : "dark"} theme`;
    };

    const applyTheme = (theme, persist) => {
        const selectedTheme = theme === "dark" ? "dark" : "light";
        document.documentElement.setAttribute("data-bs-theme", selectedTheme);
        updateThemeButton(selectedTheme);
        if (persist) {
            try {
                localStorage.setItem(themeKey, selectedTheme);
            } catch { }
        }
    };

    let savedTheme = "light";
    try {
        savedTheme = localStorage.getItem(themeKey) === "dark" ? "dark" : "light";
    } catch { }
    applyTheme(savedTheme, false);

    themeButton?.addEventListener("click", () => {
        const current = document.documentElement.getAttribute("data-bs-theme");
        applyTheme(current === "dark" ? "light" : "dark", true);
    });

    const sidebar = document.getElementById("appSidebar");
    const sidebarToggle = document.getElementById("sidebarToggle");
    const backdrop = document.getElementById("sidebarBackdrop");
    const sidebarCollapsedKey = "mdms-sidebar-collapsed";
    const isMobileNavigation = () => window.matchMedia("(max-width: 767.98px)").matches;

    const setDesktopSidebarCollapsed = (isCollapsed, persist = true) => {
        if (!sidebar || !sidebarToggle) return;
        document.body.classList.toggle("sidebar-collapsed", isCollapsed);
        sidebarToggle.setAttribute("aria-expanded", String(!isCollapsed));
        sidebarToggle.setAttribute("aria-label", isCollapsed ? "Expand navigation" : "Collapse navigation");
        sidebarToggle.title = isCollapsed ? "Expand navigation" : "Collapse navigation";
        if (persist) {
            try {
                localStorage.setItem(sidebarCollapsedKey, String(isCollapsed));
            } catch { }
        }
    };

    const setSidebarOpen = (isOpen) => {
        if (!sidebar || !sidebarToggle || !backdrop) return;
        sidebar.classList.toggle("is-open", isOpen);
        sidebarToggle.setAttribute("aria-expanded", String(isOpen));
        sidebarToggle.setAttribute("aria-label", isOpen ? "Close navigation" : "Open navigation");
        backdrop.hidden = !isOpen;
        document.body.classList.toggle("sidebar-open", isOpen);
    };

    sidebarToggle?.addEventListener("click", () => {
        if (isMobileNavigation()) {
            setSidebarOpen(sidebarToggle.getAttribute("aria-expanded") !== "true");
            return;
        }

        setDesktopSidebarCollapsed(!document.body.classList.contains("sidebar-collapsed"));
    });
    backdrop?.addEventListener("click", () => setSidebarOpen(false));
    sidebar?.querySelectorAll("a").forEach((link) => {
        link.addEventListener("click", () => {
            if (isMobileNavigation()) setSidebarOpen(false);
        });
    });
    document.addEventListener("keydown", (event) => {
        if (event.key === "Escape" && isMobileNavigation()) setSidebarOpen(false);
    });
    window.addEventListener("resize", () => {
        if (isMobileNavigation()) {
            setSidebarOpen(false);
        } else {
            setSidebarOpen(false);
            setDesktopSidebarCollapsed(document.body.classList.contains("sidebar-collapsed"), false);
        }
    });

    if (sidebar && sidebarToggle) {
        let initiallyCollapsed = false;
        try {
            initiallyCollapsed = localStorage.getItem(sidebarCollapsedKey) === "true";
        } catch { }

        if (isMobileNavigation()) {
            setSidebarOpen(false);
        } else {
            setDesktopSidebarCollapsed(initiallyCollapsed, false);
        }
    }

    const pageLoading = document.querySelector("[data-page-loading]");
    if (pageLoading instanceof HTMLElement) {
        const showPageLoading = () => {
            pageLoading.hidden = false;
            document.documentElement.setAttribute("aria-busy", "true");
        };

        document.addEventListener("submit", (event) => {
            if (event.target instanceof HTMLFormElement) showPageLoading();
        });

        document.addEventListener("click", (event) => {
            if (!(event.target instanceof Element)) return;
            const link = event.target.closest("a[href]");
            if (!(link instanceof HTMLAnchorElement)) return;

            const destination = new URL(link.href, window.location.href);
            const current = new URL(window.location.href);
            if (destination.origin === current.origin &&
                (destination.pathname !== current.pathname || destination.search !== current.search)) {
                showPageLoading();
            }
        });
    }

    document.querySelectorAll("[data-time-range-toggle]").forEach((toggle) => {
        toggle.addEventListener("click", (event) => {
            const button = event.target.closest("button[data-time-range]");
            if (!button || !toggle.contains(button)) return;

            toggle.querySelectorAll("button[data-time-range]").forEach((option) => {
                const selected = option === button;
                option.setAttribute("aria-pressed", String(selected));
                option.classList.toggle("btn-primary", selected);
                option.classList.toggle("btn-outline-secondary", !selected);
            });

            toggle.dispatchEvent(new CustomEvent("mdms:time-range-change", {
                bubbles: true,
                detail: { id: toggle.dataset.timeRangeToggle, range: button.dataset.timeRange }
            }));
        });
    });

    document.querySelectorAll("[data-password-toggle]").forEach((button) => {
        button.addEventListener("click", () => {
            const input = document.getElementById(button.dataset.passwordToggle);
            if (!input) return;
            const reveal = input.type === "password";
            input.type = reveal ? "text" : "password";
            button.textContent = reveal ? "Hide" : "Show";
            button.setAttribute("aria-label", `${reveal ? "Hide" : "Show"} password`);
        });
    });

    document.querySelectorAll("[data-select-all]").forEach((master) => {
        master.addEventListener("change", () => {
            const table = master.closest("table");
            table?.querySelectorAll("[data-row-select]").forEach((checkbox) => {
                checkbox.checked = master.checked;
            });
        });
    });

    document.querySelectorAll("[data-toast-trigger]").forEach((button) => {
        button.addEventListener("click", () => {
            const toastElement = document.querySelector(button.dataset.toastTrigger);
            if (toastElement && window.bootstrap?.Toast) {
                window.bootstrap.Toast.getOrCreateInstance(toastElement).show();
            }
        });
    });

    document.querySelectorAll("[data-modal-confirm]").forEach((button) => {
        button.addEventListener("click", () => {
            document.dispatchEvent(new CustomEvent(button.dataset.modalConfirm || "mdms:modal-confirmed", {
                detail: { id: button.dataset.modalId }
            }));
        });
    });
})();
