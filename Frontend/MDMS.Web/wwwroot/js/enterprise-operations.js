(() => {
  const loadingState = document.querySelector("[data-enterprise-loading]");
  if (!(loadingState instanceof HTMLElement)) return;

  const showLoading = () => {
    loadingState.hidden = false;
    document.documentElement.setAttribute("aria-busy", "true");
  };

  document.addEventListener("submit", (event) => {
    if (event.target instanceof HTMLFormElement) showLoading();
  });

  document.addEventListener("click", (event) => {
    if (!(event.target instanceof Element)) return;
    const link = event.target.closest("a[href]");
    if (!(link instanceof HTMLAnchorElement)) return;

    const destination = new URL(link.href, window.location.href);
    if (destination.origin === window.location.origin && destination.pathname.startsWith("/enterprise/")) {
      showLoading();
    }
  });
})();
