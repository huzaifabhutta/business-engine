// Runs one application: signing in, the frame around its pages, which page is open, and what changed elsewhere.

import * as api from "./api.js";
import { mayUse, openBusiness, setPages, usable } from "./applications.js";
import { copyState } from "./copy.js";
import { h, openedLater, openSheet, say, show, turnTo, untilReleased } from "./dom.js";
import { createFrame } from "./frame.js";
import { guestState } from "./guests.js";
import { healthState } from "./health.js";
import { icon } from "./icons.js";
import { languageButton } from "./language.js";
import { readNames } from "./names.js";
import { printerState } from "./printers.js";
import { start } from "./start.js";
import { taxState } from "./tax.js";
import { currentLanguage, explain, speak, t } from "./words.js";

const app = document.getElementById("app");
const problem = error => say(explain(error), "bad");

/** Most people never open such a page, so its files are only loaded for whoever does. */
export const later = (entry, load) => openedLater(entry, () => load().catch(() => { throw new api.NoConnection(); }), problem);

/** "pagesOf" gets the site, what the active business adds, the role of the person, and how to draw everything again. */
export function runApplication(name, pagesOf) {
  let stopListening = () => {};
  let current = null;
  let turn = 0;
  let isAtTheDoor = false;

  speak(api.recall("language") ?? "en");
  api.onSignedOut(goToTheDoor);
  begin();

  // The answer to signing out and the open connection both say it. The second one must not interrupt whoever signs in by then.
  function goToTheDoor() {
    if (!isAtTheDoor) begin();
  }

  function begin() {
    isAtTheDoor = !api.person();
    stopListening();
    stopListening = () => {};
    window.onhashchange = null;
    current?.release?.();
    current = null;

    // Someone can sign out or change the language while the pages still load. What was begun before must not go on then.
    const mine = ++turn;
    start(app, site => work(site, () => mine === turn).catch(problem));
  }

  async function work(site, isWanted) {
    if (!mayUse(name, site)) { location.replace("/"); return; }
    const business = await openBusiness(name, site);
    await untilReleased();
    if (!isWanted()) return;
    isAtTheDoor = false;
    if (!site.isDisplay) api.keep("application", name);
    const readSite = async () => { Object.assign(site, await api.readSite(currentLanguage())); };
    const status = h("p", { class: "offline", hidden: true }, t("offline"));
    let page = h("main", { class: "page" });
    let opened = null;

    // Nobody signed in on a display, so there is nobody who could do something about these.
    const signs = site.isDisplay ? [] : [taxState(), copyState(), healthState(), printerState(), ...(business.takesOrders ? [guestState(business.placeOf)] : [])];
    const stopSigns = () => signs.forEach(sign => sign.stop());
    stopListening = stopSigns;
    const role = api.person()?.role ?? null;
    const pages = pagesOf({ site, business, role, begin, readSite }).filter(p => !p.roles || p.roles.includes(role));
    setPages(pages.map(p => p.name));

    const frame = createFrame({
      place: h("strong", { class: "business" }, site.businessName), person: api.person()?.name,
      tools: [applicationsButton(), signs.map(sign => sign.button), languageButton(begin)],
      leave: site.isDisplay ? null : () => api.signOut().catch(() => {}).then(goToTheDoor), alerts: [status, signs.map(sign => sign.line)], page,
    });
    show(app, frame.element);

    await Promise.all([readNames(), business.refresh(null)]).catch(problem);
    if (!isWanted()) return;
    window.onhashchange = open;
    open();
    const stopChanges = api.listen(async changed => {
      // New settings from the internet can be about anything.
      const type = changed === "settings.received" ? null : changed;
      try {
        if (type === null || type === "settings.applied") await Promise.all([readNames(), readSite()]);
        await business.refresh(type);
        await current?.update?.(type);
        for (const sign of signs) await sign.update?.(type);
      } catch { /* The next change, or the next connection, reads everything again. */ }
    }, isConnected => { status.hidden = isConnected; });
    stopListening = () => { stopChanges(); stopSigns(); };

    function open() {
      // The browser can report an address that is open already. Opening it again would close it first, and an order that is still empty would be gone.
      if (location.hash === opened) return;
      opened = location.hash;
      const [wanted, ...rest] = location.hash.slice(2).split("/");
      const found = pages.find(p => p.name === wanted) ?? pages[0];
      if (!found) return;
      const args = rest.map(decodeURIComponent);
      frame.showPages(pages, found.tabOf?.(args) ?? found.name);
      current?.close?.();
      page = turnTo(page, found.name);
      current = found.open(page, args) ?? null;
    }
  }
}

function applicationsButton() {
  const all = usable();
  return all.length > 1 && h("button", { type: "button", class: "quiet applications", "aria-label": t("applications"), onclick: () =>
    openSheet(t("applications"), () => h("nav", { class: "other-pages" },
      all.map(({ name, title, address, isOpen }) => h("a", { href: address, "aria-current": isOpen ? "true" : null }, icon(name), h("span", {}, t(title)))))) },
  icon("applications"), h("span", {}, t("applications")));
}
