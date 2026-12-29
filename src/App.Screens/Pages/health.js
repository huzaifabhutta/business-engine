// A line under the header while something about the main computer needs attention. It goes away by itself.

import * as api from "./api.js";
import { h, openSheet, show } from "./dom.js";
import { isKnown, t } from "./words.js";

export function healthState() {
  const line = h("button", { type: "button", class: "health", hidden: true, onclick: () => explainHealth(health) });
  let health = null;
  const update = async () => {
    health = await api.ask("ReadHealth");
    line.hidden = health.warnings.length === 0;
    show(line, health.warnings.map(code => h("span", {}, "⚠ ", t(code))));
  };
  update().catch(() => {});
  const timer = setInterval(() => update().catch(() => {}), 30000);
  return { line, stop: () => clearInterval(timer) };
}

function explainHealth({ warnings, backupProblem }) {
  openSheet(t("health"), () => h("div", { class: "facts" },
    warnings.map(code => h("section", {}, h("h3", {}, t(code)), h("p", {}, t(`${code}.do`)),
      code === "health.no-backup" && backupProblem && h("p", { class: "warning" }, t(isKnown(backupProblem) ? backupProblem : "health.code", { code: backupProblem }))))));
}
