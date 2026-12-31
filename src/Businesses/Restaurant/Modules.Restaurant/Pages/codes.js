// The codes on the tables, which guests scan to order on their own phone.

import * as api from "../../shared/api.js";
import { action, h, openSheet, say, show } from "../../shared/dom.js";
import { drawCode } from "../../shared/qr.js";
import { explain, t, tell } from "../../shared/words.js";
import { data } from "./data.js";

const Module = "selfordering";
const problem = error => say(explain(error), "bad");
const isOn = () => data.site.modules.includes(Module);
const namesOf = table => ["en", "ur"].map(language => tell(language, {}, "table", { name: table.name }));
const spotOf = table => ({ spotId: table.tableId, name: t("table", { name: table.name }), channel: "dine-in", attributes: { table: table.tableId }, isActive: table.isActive });

export const codesPage = {
  name: "codes",

  // Rarely needed, so it is behind a button there and not in the header.
  tabOf: () => "plan",

  // While the module is off, nobody has its own permission. The page still has to say how to switch it on.
  get needs() { return isOn() ? "selfordering.manage-codes" : "restaurant.manage-tables"; },
  open(page, [printed, only]) {
    const start = printed === "print" ? () => openPrint(page, only ?? null) : () => openList(page);
    if (isOn()) start().catch(problem);
    else show(page, explainModule());
    return { update: type => isOn() && printed !== "print" && (type === null || /^(selfordering|restaurant\.(save-(table|area)|arrange-area))/.test(type)) ? start() : null };
  },
};

// A code belongs to the table and not to its name. So after a new name, the old paper still works, and guests see the new name.
export async function keepSpot(table) {
  if (!isOn()) return;
  const spots = await api.ask("selfordering.ListSpots");
  if (spots.some(s => s.spot.spotId === table.tableId && !isSame(s.spot, table))) await api.send("selfordering.SaveSpot", { spot: spotOf(table) });
}

// The next one who prints may speak the other language. That is no reason to change it.
const isSame = (spot, table) => namesOf(table).includes(spot.name) && spot.isActive === table.isActive;

const explainModule = () => h("section", { class: "narrow" },
  h("h1", {}, t("codes")), h("p", {}, t("codes.explain")),
  api.may("settings.change")
    ? h("div", { class: "actions" }, h("button", { type: "button", class: "main", onclick: action(async () => {
      await api.send("SwitchModule", { module: Module, isOn: true });
      location.reload();
    }, problem) }, t("codes.start")))
    : h("p", { class: "hint" }, t("codes.ask-owner")));

async function openList(page) {
  const [spots, isEachSeen] = await Promise.all([api.ask("selfordering.ListSpots"), api.ask("selfordering.ReadAcceptance")]);
  const withCode = new Set(spots.map(s => s.spot.spotId));
  const tables = data.tables.filter(table => table.isActive);
  const seesEach = h("input", { type: "checkbox", checked: isEachSeen, onchange: async event => {
    try {
      await api.send("selfordering.ChooseAcceptance", { staffSeeEachOrder: event.target.checked });
      say(t("saved"));
    } catch (error) {
      event.target.checked = !event.target.checked;
      problem(error);
    }
  } });
  show(page,
    h("div", { class: "actions" }, h("button", { type: "button", onclick: () => { location.hash = "#/plan"; } }, t("back"))),
    h("section", {}, h("h1", {}, t("codes")), h("p", { class: "hint" }, t("codes.explain")),
      api.onlineAddress() ? null : h("p", { class: "warning" }, t("codes.offline")),
      h("div", { class: "actions" }, h("button", { type: "button", class: "main", disabled: !tables.length || !api.onlineAddress(), onclick: () => { location.hash = "#/codes/print"; } }, t("codes.print-all"))),
      h("label", { class: "check" }, seesEach, h("span", {}, t("codes.see-each"), h("small", { class: "block" }, t("codes.see-each-explain"))))),
    tables.length === 0 && h("p", { class: "empty" }, t("no-tables")),
    data.areas.map(area => ({ area, tables: tables.filter(table => table.areaId === area.areaId) })).filter(a => a.tables.length).map(a => h("section", {},
      h("h1", {}, a.area.name),
      h("div", { class: "rows" }, a.tables.map(table => h("div", { class: "row" },
        h("div", {}, h("strong", {}, t("table", { name: table.name })), h("small", {}, t(withCode.has(table.tableId) ? "codes.has" : "codes.has-none"))),
        h("div", { class: "choices" },
          h("button", { type: "button", disabled: !api.onlineAddress(), onclick: () => { location.hash = `#/codes/print/${table.tableId}`; } }, t("codes.print")),
          withCode.has(table.tableId) && h("button", { type: "button", onclick: () => replace(table) }, t("codes.replace")))))))),
    api.may("settings.change") && h("div", { class: "actions" }, h("button", { type: "button", class: "quiet", onclick: stop }, t("codes.stop"))));
}

function replace(table) {
  openSheet(t("table", { name: table.name }), close => h("form", { onsubmit: action(async () => {
    await api.send("selfordering.ReplaceCode", { spotId: table.tableId });
    close();
    if (api.onlineAddress()) location.hash = `#/codes/print/${table.tableId}`;
    say(t("codes.replaced"));
  }, problem) }, h("p", {}, t("codes.replace-explain")), h("button", { class: "danger" }, t("codes.replace"))));
}

function stop() {
  openSheet(t("codes.stop"), () => h("form", { onsubmit: action(async () => {
    await api.send("SwitchModule", { module: Module, isOn: false });
    location.reload();
  }, problem) }, h("p", {}, t("codes.stop-explain")), h("button", { class: "danger" }, t("codes.stop"))));
}

async function openPrint(page, only) {
  // Tables that never had a code get one now.
  const known = new Map((await api.ask("selfordering.ListSpots")).map(s => [s.spot.spotId, s.spot]));
  const wanted = data.tables.filter(table => only ? table.tableId === only : table.isActive);
  for (const table of wanted) {
    const spot = known.get(table.tableId);
    if (!spot || !isSame(spot, table)) await api.send("selfordering.SaveSpot", { spot: spotOf(table) });
  }

  const codes = await api.ask("selfordering.DrawCodes", { address: `${api.onlineAddress()}/order`, spotId: only });
  const inUse = new Set(wanted.map(table => table.tableId));
  show(page,
    h("div", { class: "actions no-print" },
      h("button", { type: "button", onclick: () => { location.hash = "#/codes"; } }, t("back")),
      h("button", { type: "button", class: "main", onclick: () => window.print() }, t("codes.print")),
      h("p", { class: "hint" }, t("codes.paper"))),
    h("div", { class: "code-cards" }, codes.filter(c => inUse.has(c.spotId)).map(card)));
}

// Both languages, because nobody knows who will sit there.
const card = code => h("section", { class: "code-card" },
  h("p", { class: "code-business", dir: "auto" }, data.site.businessName),
  drawCode(code.rows, code.link),
  h("p", { class: "code-table", dir: "auto" }, code.name),
  h("p", { lang: "en", dir: "ltr" }, tell("en", {}, "codes.scan")),
  h("p", { lang: "ur", dir: "rtl" }, tell("ur", {}, "codes.scan")));
