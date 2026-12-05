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
    const isMobileNavigation = () => window.matchMedia("(max-width: 1023.98px)").matches;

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
        const wasOpen = sidebar.classList.contains("is-open");
        sidebar.classList.toggle("is-open", isOpen);
        sidebarToggle.setAttribute("aria-expanded", String(isOpen));
        sidebarToggle.setAttribute("aria-label", isOpen ? "Close navigation" : "Open navigation");
        backdrop.hidden = !isOpen;
        document.body.classList.toggle("sidebar-open", isOpen);
        if (isOpen && !wasOpen) {
            sidebar.querySelector("a")?.focus();
        } else if (!isOpen && wasOpen) {
            sidebarToggle.focus();
        }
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
    const isFileDownload = (event) =>
        event.target instanceof HTMLFormElement &&
        (event.target.hasAttribute("data-file-download") || event.submitter?.hasAttribute("data-file-download"));
    if (pageLoading instanceof HTMLElement) {
        const showPageLoading = () => {
            pageLoading.hidden = false;
            document.documentElement.setAttribute("aria-busy", "true");
        };

        document.addEventListener("submit", (event) => {
            if (event.target instanceof HTMLFormElement && !event.defaultPrevented && !isFileDownload(event)) showPageLoading();
        });

        document.addEventListener("click", (event) => {
            if (!(event.target instanceof Element)) return;
            const link = event.target.closest("a[href]");
            if (!(link instanceof HTMLAnchorElement) || link.hasAttribute("data-file-download")) return;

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

    document.addEventListener("submit", (event) => {
        const form = event.target;
        if (!(form instanceof HTMLFormElement) || event.defaultPrevented || isFileDownload(event)) return;
        if (form.dataset.mdmsSubmitting === "true") {
            event.preventDefault();
            return;
        }
        form.dataset.mdmsSubmitting = "true";
        const submitButtons = form.querySelectorAll('button[type="submit"], input[type="submit"]');
        submitButtons.forEach((button) => {
            if (button instanceof HTMLButtonElement || button instanceof HTMLInputElement) {
                if (!button.disabled) {
                    button.dataset.mdmsWasEnabled = "true";
                    button.disabled = true;
                }
                button.classList.add("is-submitting");
            }
        });
    });

    window.addEventListener("pageshow", () => {
        document.querySelectorAll('form[data-mdms-submitting="true"]').forEach((form) => {
            delete form.dataset.mdmsSubmitting;
        });
        document.querySelectorAll("button[data-mdms-was-enabled], input[data-mdms-was-enabled]").forEach((element) => {
            if (element instanceof HTMLButtonElement || element instanceof HTMLInputElement) {
                element.disabled = false;
                delete element.dataset.mdmsWasEnabled;
            }
        });
        document.querySelectorAll(".is-submitting").forEach((element) => {
            element.classList.remove("is-submitting");
        });
    });

    document.addEventListener("change", (event) => {
        const target = event.target;
        if (!(target instanceof HTMLSelectElement)) return;
        const form = target.form;
        if (!(form instanceof HTMLFormElement)) return;

        const isGetForm = (form.getAttribute("method") || "").trim().toLowerCase() === "get";
        const isRoleSwitchForm = form.classList.contains("dev-switch-form");
        if (!isGetForm && !isRoleSwitchForm) return;

        const pageInput = form.querySelector('input[name="page"]');
        if (pageInput instanceof HTMLInputElement) {
            pageInput.value = "1";
        }

        if (typeof form.requestSubmit === "function") {
            form.requestSubmit();
        } else {
            form.submit();
        }
    });

    const languageSelect = document.getElementById("languageSelect");
    if (languageSelect instanceof HTMLSelectElement) {
        const languageKey = "mdms-language";
        try {
            const savedLanguage = localStorage.getItem(languageKey);
            if (savedLanguage && Array.from(languageSelect.options).some((opt) => opt.value === savedLanguage)) {
                languageSelect.value = savedLanguage;
            }
        } catch { }

        languageSelect.addEventListener("change", () => {
            try {
                localStorage.setItem(languageKey, languageSelect.value);
            } catch { }
        });
    }

    const closeAllCustomSelects = (exceptWrapper = null) => {
        document.querySelectorAll(".mdms-select.is-open").forEach((wrapper) => {
            if (wrapper === exceptWrapper) return;
            wrapper.classList.remove("is-open");
            const trigger = wrapper.querySelector(".mdms-select-trigger");
            const menu = wrapper.querySelector(".mdms-select-menu");
            if (trigger) trigger.setAttribute("aria-expanded", "false");
            if (menu instanceof HTMLElement) menu.hidden = true;
        });
    };

    const enhanceSelect = (select) => {
        if (!(select instanceof HTMLSelectElement) || select.dataset.mdmsEnhanced === "true") return;
        select.dataset.mdmsEnhanced = "true";

        const wrapper = document.createElement("div");
        wrapper.className = "mdms-select";
        if (select.classList.contains("form-select-sm")) {
            wrapper.classList.add("is-sm");
        }

        const trigger = document.createElement("button");
        trigger.type = "button";
        trigger.className = "mdms-select-trigger";
        trigger.setAttribute("aria-haspopup", "listbox");
        trigger.setAttribute("aria-expanded", "false");
        if (select.disabled) trigger.disabled = true;

        const ariaLabel = select.getAttribute("aria-label");
        if (ariaLabel) trigger.setAttribute("aria-label", ariaLabel);

        const valueSpan = document.createElement("span");
        valueSpan.className = "mdms-select-value";

        const chevron = document.createElementNS("http://www.w3.org/2000/svg", "svg");
        chevron.setAttribute("class", "mdms-select-chevron");
        chevron.setAttribute("viewBox", "0 0 20 20");
        chevron.setAttribute("fill", "none");
        chevron.setAttribute("stroke", "currentColor");
        chevron.setAttribute("stroke-width", "1.75");
        chevron.setAttribute("aria-hidden", "true");
        const path = document.createElementNS("http://www.w3.org/2000/svg", "path");
        path.setAttribute("d", "M6 8l4 4 4-4");
        path.setAttribute("stroke-linecap", "round");
        path.setAttribute("stroke-linejoin", "round");
        chevron.appendChild(path);

        trigger.appendChild(valueSpan);
        trigger.appendChild(chevron);

        const menu = document.createElement("ul");
        menu.className = "mdms-select-menu";
        menu.setAttribute("role", "listbox");
        menu.hidden = true;

        const syncFromSelect = () => {
            const selectedOption = select.options[select.selectedIndex] || select.options[0];
            valueSpan.textContent = selectedOption ? selectedOption.textContent : "";
            menu.querySelectorAll(".mdms-select-option").forEach((optBtn) => {
                const isSelected = optBtn.dataset.value === select.value;
                optBtn.classList.toggle("is-selected", isSelected);
                optBtn.setAttribute("aria-selected", String(isSelected));
            });
        };

        Array.from(select.options).forEach((opt) => {
            const li = document.createElement("li");
            li.setAttribute("role", "none");
            const optBtn = document.createElement("button");
            optBtn.type = "button";
            optBtn.className = "mdms-select-option";
            optBtn.setAttribute("role", "option");
            optBtn.dataset.value = opt.value;
            optBtn.textContent = opt.textContent;
            if (opt.disabled) optBtn.disabled = true;

            optBtn.addEventListener("click", () => {
                const changed = select.value !== opt.value;
                select.value = opt.value;
                syncFromSelect();
                closeAllCustomSelects();
                trigger.focus();
                if (changed) {
                    select.dispatchEvent(new Event("change", { bubbles: true }));
                }
            });

            li.appendChild(optBtn);
            menu.appendChild(li);
        });

        trigger.addEventListener("click", () => {
            const willOpen = !wrapper.classList.contains("is-open");
            closeAllCustomSelects(willOpen ? wrapper : null);
            wrapper.classList.toggle("is-open", willOpen);
            trigger.setAttribute("aria-expanded", String(willOpen));
            menu.hidden = !willOpen;
            if (willOpen) {
                const selected = menu.querySelector(".mdms-select-option.is-selected");
                if (selected instanceof HTMLElement) selected.scrollIntoView({ block: "nearest" });
            }
        });

        wrapper.addEventListener("keydown", (event) => {
            const options = Array.from(menu.querySelectorAll(".mdms-select-option:not(:disabled)"));
            if (event.key === "Escape") {
                closeAllCustomSelects();
                trigger.focus();
                return;
            }
            if (event.key === "ArrowDown" || event.key === "ArrowUp") {
                event.preventDefault();
                if (!wrapper.classList.contains("is-open")) {
                    trigger.click();
                    return;
                }
                const currentIndex = options.indexOf(document.activeElement);
                const nextIndex = event.key === "ArrowDown"
                    ? (currentIndex + 1) % options.length
                    : (currentIndex - 1 + options.length) % options.length;
                options[nextIndex]?.focus();
            }
        });

        select.addEventListener("focus", () => trigger.focus());
        select.addEventListener("change", syncFromSelect);

        syncFromSelect();
        select.parentNode?.insertBefore(wrapper, select);
        select.classList.add("mdms-select-native");
        select.tabIndex = -1;
        wrapper.appendChild(select);
        wrapper.appendChild(trigger);
        wrapper.appendChild(menu);
    };

    document.querySelectorAll("select").forEach(enhanceSelect);

    document.addEventListener("click", (event) => {
        if (!(event.target instanceof Node)) return;
        const inside = event.target instanceof Element ? event.target.closest(".mdms-select") : null;
        if (!inside) closeAllCustomSelects();
    });
})();
