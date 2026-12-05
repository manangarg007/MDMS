(() => {
    "use strict";

    const script = document.currentScript;
    const timeoutMs = Number(script?.dataset.timeoutMs);
    const userId = script?.dataset.userId || "unknown";
    const logoutForm = document.getElementById(script?.dataset.logoutForm || "idleLogoutForm");
    if (!Number.isFinite(timeoutMs) || timeoutMs <= 0 || !logoutForm) return;

    const storageKey = `mdms_razor_idle_${userId}`;
    const channel = typeof BroadcastChannel === "function"
        ? new BroadcastChannel(`mdms_razor_idle_${userId}`)
        : null;
    let lastActivity = Date.now();
    let lastPublished = 0;
    let timer;
    let loggingOut = false;

    const schedule = () => {
        clearTimeout(timer);
        timer = setTimeout(logout, Math.max(0, lastActivity + timeoutMs - Date.now()));
    };

    const publish = (type, timestamp = Date.now()) => {
        const message = { type, timestamp };
        try {
            localStorage.setItem(storageKey, JSON.stringify(message));
        } catch { }
        channel?.postMessage(message);
    };

    const accept = message => {
        if (!message || !Number.isFinite(message.timestamp)) return;
        if (message.type === "logout") {
            loggingOut = true;
            window.location.assign("/login");
            return;
        }
        if (message.type === "activity" && message.timestamp > lastActivity) {
            lastActivity = message.timestamp;
            schedule();
        }
    };

    function logout() {
        if (loggingOut) return;
        loggingOut = true;
        publish("logout");
        if (typeof logoutForm.requestSubmit === "function") logoutForm.requestSubmit();
        else logoutForm.submit();
    }

    const onActivity = () => {
        if (loggingOut) return;
        const now = Date.now();
        if (now - lastActivity < 1000) return;
        lastActivity = now;
        schedule();
        lastPublished = lastActivity;
        publish("activity", lastActivity);
    };

    ["pointerdown", "keydown", "mousemove", "touchstart", "scroll"].forEach(eventName => {
        window.addEventListener(eventName, onActivity, { passive: true });
    });
    window.addEventListener("storage", event => {
        if (event.key !== storageKey || !event.newValue) return;
        try { accept(JSON.parse(event.newValue)); } catch { }
    });
    channel?.addEventListener("message", event => accept(event.data));

    lastPublished = lastActivity;
    publish("activity", lastActivity);
    schedule();
})();
