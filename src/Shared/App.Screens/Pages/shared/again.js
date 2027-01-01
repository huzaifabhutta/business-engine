// Stands inside each first page. If a file of the page does not come, nothing else can run there, and the page would stay empty until somebody loads it again.
(() => {
  const pause = 1500;
  let isWaiting = false;
  addEventListener("error", ({ target }) => {
    const isNeeded = target.tagName === "SCRIPT" || (target.tagName === "LINK" && target.rel === "stylesheet");
    if (!isNeeded || isWaiting) return;
    isWaiting = true;
    setTimeout(look, pause);
  }, true);

  // Without an answer, the browser would show a page of its own, and not every browser comes back from there.
  async function look() {
    const isThere = await fetch(location.pathname, { cache: "no-store", signal: AbortSignal.timeout(10000) }).then(answer => answer.ok, () => false);
    if (isThere) location.reload();
    else setTimeout(look, pause);
  }
})();
