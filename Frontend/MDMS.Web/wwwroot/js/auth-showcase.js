(() => {
    const root = document.querySelector("[data-auth-showcase]");
    if (!root) return;

    const slides = Array.from(root.querySelectorAll("[data-showcase-slide]"));
    const prevButton = root.querySelector("[data-showcase-prev]");
    const nextButton = root.querySelector("[data-showcase-next]");
    if (slides.length <= 1) return;

    const prefersReducedMotion = window.matchMedia("(prefers-reduced-motion: reduce)").matches;
    const autoAdvanceMs = 5000;
    let activeIndex = 0;
    let timerId = null;

    const showSlide = (nextIndex) => {
        const targetIndex = ((nextIndex % slides.length) + slides.length) % slides.length;
        if (targetIndex === activeIndex) return;

        const currentSlide = slides[activeIndex];
        const nextSlide = slides[targetIndex];

        currentSlide.classList.remove("is-active", "is-entering");
        currentSlide.hidden = true;

        nextSlide.hidden = false;
        if (!prefersReducedMotion) {
            nextSlide.classList.add("is-entering");
            // Force reflow so the right-to-left entrance transition runs cleanly.
            void nextSlide.offsetWidth;
            nextSlide.classList.remove("is-entering");
        }
        nextSlide.classList.add("is-active");
        activeIndex = targetIndex;
    };

    const stopAutoAdvance = () => {
        if (timerId !== null) {
            window.clearInterval(timerId);
            timerId = null;
        }
    };

    const startAutoAdvance = () => {
        stopAutoAdvance();
        if (prefersReducedMotion) return;
        timerId = window.setInterval(() => {
            showSlide(activeIndex + 1);
        }, autoAdvanceMs);
    };

    prevButton?.addEventListener("click", () => {
        showSlide(activeIndex - 1);
        startAutoAdvance();
    });

    nextButton?.addEventListener("click", () => {
        showSlide(activeIndex + 1);
        startAutoAdvance();
    });

    root.addEventListener("mouseenter", stopAutoAdvance);
    root.addEventListener("mouseleave", startAutoAdvance);
    root.addEventListener("focusin", stopAutoAdvance);
    root.addEventListener("focusout", (event) => {
        if (!root.contains(event.relatedTarget)) {
            startAutoAdvance();
        }
    });

    startAutoAdvance();
})();
