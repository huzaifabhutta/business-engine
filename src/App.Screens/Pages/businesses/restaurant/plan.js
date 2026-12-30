// Areas, tables, kitchens and bars.

import * as api from "../../shared/api.js";
import { action, field, h, openSheet, say, show } from "../../shared/dom.js";
import { explain, t } from "../../shared/words.js";
import { keepSpot } from "./codes.js";
import { data, placeOf, refresh } from "./data.js";

const problem = error => say(explain(error), "bad");

export const planPage = {
  name: "plan",
  title: "plan",
  roles: ["Manager", "Owner"],
  open(page) {
    const render = () => show(page,
      h("div", { class: "actions" },
        h("button", { type: "button", onclick: () => editArea() }, t("new-area")),
        data.areas.some(a => a.isActive) && h("button", { type: "button", class: "main", onclick: () => editTable() }, t("new-table")),
        h("button", { type: "button", onclick: () => editPlace() }, t("new-place")),
        h("button", { type: "button", onclick: () => { location.hash = "#/codes"; } }, t("codes"))),
      data.areas.map(area => h("section", { class: area.isActive ? null : "off" },
        h("h1", {}, area.name, " ", h("button", { type: "button", class: "quiet", onclick: () => editArea(area) }, t("change"))),
        h("div", { class: "tables" }, data.tables.filter(table => table.areaId === area.areaId).map(table =>
          h("button", { type: "button", class: `table ${table.isActive ? "free" : "off"}`, onclick: () => editTable(table) },
            h("span", { class: "table-name" }, table.name), h("span", { class: "table-more" }, t("seats", { count: table.seats }))))))),
      data.places.length > 0 && h("section", {}, h("h1", {}, t("places")),
        h("div", { class: "rows" }, data.places.map(place => h("button", { type: "button", class: place.isActive ? "row" : "row off", onclick: () => editPlace(place) },
          h("div", {}, h("strong", {}, place.name), h("small", {}, data.groups.filter(g => place.groupIds.includes(g.groupId)).map(g => g.name).join(", "))),
          h("span", { class: "prices" }, place.hasScreen && h("span", {}, t("screen")), place.hasPrinter && h("span", {}, t("printer"))))))));
    render();
    return { update: type => { if (type === null || !type.startsWith("order.")) render(); } };
  },
};

async function saved(close) {
  await refresh(null);
  close();
  say(t("saved"));
}

function editArea(area) {
  const name = h("input", { required: true, maxlength: 60, value: area?.name ?? "", autocomplete: "off" });
  const isActive = h("input", { type: "checkbox", checked: area?.isActive ?? true });
  openSheet(area?.name ?? t("new-area"), close => h("form", { onsubmit: action(async () => {
    const position = area?.position ?? Math.max(0, ...data.areas.map(a => a.position)) + 1;
    await api.send("restaurant.SaveArea", { area: { areaId: area?.areaId ?? api.newId(), name: name.value, position, isActive: isActive.checked } });
    await saved(close);
  }, problem) }, field(t("name"), name), area && h("label", { class: "check" }, isActive, t("in-use")), h("button", { class: "main" }, t("save"))));
}

function editTable(table) {
  // The next number is almost always what is wanted.
  const numbers = data.tables.filter(one => one.isActive && /^\d{1,4}$/.test(one.name)).map(one => Number(one.name));
  const name = h("input", { required: true, maxlength: 60, value: table?.name ?? Math.max(0, ...numbers) + 1, autocomplete: "off" });
  const seats = h("input", { required: true, type: "number", min: 1, max: 500, value: table?.seats ?? 4, dir: "ltr" });
  const area = h("select", {}, data.areas.filter(a => a.isActive || a.areaId === table?.areaId).map(a => h("option", { value: a.areaId, selected: a.areaId === table?.areaId }, a.name)));
  const isActive = h("input", { type: "checkbox", checked: table?.isActive ?? true });
  openSheet(table ? t("table", { name: table.name }) : t("new-table"), close => h("form", { onsubmit: action(async () => {
    const next = { tableId: table?.tableId ?? api.newId(), areaId: area.value, name: name.value, seats: Number(seats.value), isActive: isActive.checked };
    await api.send("restaurant.SaveTable", { table: next });
    await keepSpot(next);
    await saved(close);
  }, problem) }, field(t("name"), name), h("div", { class: "pair" }, field(t("seats-count"), seats), field(t("area"), area)),
  table && h("label", { class: "check" }, isActive, t("in-use")), h("button", { class: "main" }, t("save"))));
}

function editPlace(place) {
  const name = h("input", { required: true, maxlength: 60, value: place?.name ?? "", autocomplete: "off" });
  const check = value => h("input", { type: "checkbox", checked: value });
  const [hasScreen, hasPrinter, isActive] = [check(place?.hasScreen ?? true), check(place?.hasPrinter ?? false), check(place?.isActive ?? true)];
  const groups = data.groups.map(group => ({ group, now: placeOf(group.groupId), input: check(place?.groupIds.includes(group.groupId) ?? false) }));
  openSheet(place?.name ?? t("new-place"), close => h("form", { onsubmit: action(async () => {
    await api.send("restaurant.SavePlace", { place: {
      placeId: place?.placeId ?? api.newId(), name: name.value, position: place?.position ?? Math.max(0, ...data.places.map(p => p.position)) + 1,
      hasScreen: hasScreen.checked, hasPrinter: hasPrinter.checked, isActive: isActive.checked, groupIds: groups.filter(g => g.input.checked).map(g => g.group.groupId),
    } });
    await saved(close);
  }, problem) }, field(t("name"), name),
  h("fieldset", {}, h("legend", {}, t("made-here")), h("div", { class: "segments" }, groups.map(({ group, now, input }) =>
    h("label", {}, input, h("span", {}, group.name, now && now !== place && h("small", {}, t("now-at", { name: now.name }))))))),
  h("div", { class: "pair" }, h("label", { class: "check" }, hasScreen, t("has-screen")), h("label", { class: "check" }, hasPrinter, t("has-printer"))),
  place && h("label", { class: "check" }, isActive, t("in-use")), h("button", { class: "main" }, t("save"))));
}
