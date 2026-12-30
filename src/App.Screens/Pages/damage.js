// What to do if the main computer cannot read its records any more. Without React, because it has to work when little else does.

import * as api from "./api.js";
import { h, show } from "./dom.js";
import { dateAndTime } from "./parts.js";
import { languageButton } from "./language.js";
import { t } from "./words.js";

/** Stays until the records can be read again. Then "goOn" begins. */
export function showDamage(app, details, goOn) {
  let isForSupport = false;
  let isOpen = true;
  let timer = 0;
  draw(details);
  return { close };

  function close() {
    isOpen = false;
    clearTimeout(timer);
  }

  async function look() {
    let problem = null;
    try { await api.findSite(); } catch (error) { problem = error; }
    if (!isOpen) return;
    if (problem?.code === api.damaged) return draw(problem.details);
    close();
    goOn();
  }

  function draw(known) {
    const { details: cause, newestBackup, backupFile, hasOnlineCopy, program } = known;
    clearTimeout(timer);
    timer = setTimeout(look, 5000);
    show(app, h("main", { class: "start" }, h("div", { class: "start-card" },
      h("h1", {}, t("damage.title")),
      h("ol", { class: "steps" }, ["damage.keep", "damage.paper", "damage.call"].map(step => h("li", {}, t(step)))),
      h("dl", {},
        h("dt", {}, t("damage.backup")), h("dd", {}, newestBackup ? h("bdi", {}, dateAndTime(newestBackup)) : t("copy.never")),
        h("dt", {}, t("copy")), h("dd", {}, t(hasOnlineCopy ? "yes" : "no"))),
      // This page is made anew every few seconds, also while someone reads it out.
      h("details", { open: isForSupport, ontoggle: event => { isForSupport = event.target.open; } }, h("summary", {}, t("damage.support")),
        h("p", { class: "code", dir: "ltr" }, cause), backupFile && h("p", { class: "code", dir: "ltr" }, `${program} --restore "${backupFile}"`),
        hasOnlineCopy && h("p", { class: "code", dir: "ltr" }, `${program} --replace`)),
      languageButton(() => draw(known)))));
  }
}
