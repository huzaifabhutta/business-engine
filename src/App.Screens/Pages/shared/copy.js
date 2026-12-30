// Shows in the header when the copy on the internet was last up to date. A tap explains it.

import * as api from "./api.js";
import { h, openSheet, show } from "./dom.js";
import { dateAndTime } from "./parts.js";
import { isKnown, t } from "./words.js";

const late = 60 * 60 * 1000;

export function copyState() {
  const button = h("button", { type: "button", class: "quiet copy", hidden: true, onclick: () => explainState(state) });
  let state = null;
  const update = async () => {
    state = await api.ask("ReadSyncState");
    button.hidden = !state.isStarted;
    if (button.hidden) return;
    const isGood = isRecent(state) && !state.differenceCount;
    button.className = `quiet copy ${isGood ? "good" : "late"}`;
    button.setAttribute("aria-label", `${t("copy")}: ${isGood ? t("copy.good") : t("copy.look")}, ${shortTime(state.lastSuccessAt)}`);
    show(button, "☁ ", h("bdi", { dir: "ltr" }, shortTime(state.lastSuccessAt)));
  };
  update().catch(() => {});
  const timer = setInterval(() => update().catch(() => {}), 15000);
  return { button, stop: () => clearInterval(timer) };
}

// Short breaks are normal and nobody has to do anything about them.
const isRecent = state => state.lastSuccessAt !== null && Date.now() - new Date(state.lastSuccessAt) < late;

// The time of today, or the day if it is longer ago.
function shortTime(time) {
  if (time === null) return "–";
  const [day, clock] = dateAndTime(time).split(" ");
  return day === dateAndTime(Date.now()).split(" ")[0] ? clock : day;
}

function explainState(state) {
  const problem = state.problem && (isKnown(`copy:${state.problem}`) ? t(`copy:${state.problem}`) : t("copy.problem", { code: state.problem }));
  openSheet(t("copy"), () => h("div", { class: "facts" },
    h("p", {}, t("copy.explain")),
    h("dl", {},
      h("dt", {}, t("copy.last")), h("dd", {}, state.lastSuccessAt ? dateAndTime(state.lastSuccessAt) : t("copy.never")),
      h("dt", {}, t("copy.waiting")), h("dd", {}, String(state.waitingCount)),
      h("dt", {}, t("copy.compared")), h("dd", {}, state.comparedAt ? dateAndTime(state.comparedAt) : t("copy.never"))),
    problem && h("p", { class: "warning" }, problem),
    state.differenceCount > 0 && h("p", { class: "warning" }, t("copy.differences", { count: state.differenceCount }))));
}
