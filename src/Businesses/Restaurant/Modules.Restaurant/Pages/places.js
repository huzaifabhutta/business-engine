// Kitchens and bars: where dishes are made.

import * as api from "../../shared/api.js";
import { action, field, h, openSheet, say, show } from "../../shared/dom.js";
import { explain, t } from "../../shared/words.js";
import { data, hasDisplay, placeOf, refresh } from "./data.js";

const problem = error => say(explain(error), "bad");

export const placesPage = {
  name: "places",
  title: "places",
  needs: "restaurant.manage-tables",
  open(page) {
    const render = () => show(page,
      h("div", { class: "actions" }, h("button", { type: "button", class: "main", onclick: () => editPlace() }, t("new-place"))),
      data.places.length === 0 && h("p", { class: "empty" }, t("places.none")),
      h("div", { class: "rows" }, data.places.map(place => h("button", { type: "button", class: place.isActive ? "row" : "row off", onclick: () => editPlace(place) },
        h("div", {}, h("strong", {}, place.name), h("small", {}, data.groups.filter(g => place.groupIds.includes(g.groupId)).map(g => g.name).join(", "))),
        hasDisplay() && h("span", { class: "prices" }, place.hasScreen && h("span", {}, t("screen")), place.hasPrinter && h("span", {}, t("printer")))))));
    render();
    return { update: type => { if (type === null || !type.startsWith("order.")) render(); } };
  },
};

async function saved(close) {
  await refresh(null);
  close();
  say(t("saved"));
}

function editPlace(place) {
  const name = h("input", { required: true, maxlength: 60, value: place?.name ?? "", autocomplete: "off" });
  const check = value => h("input", { type: "checkbox", checked: value });

  // Without displays, every place prints, and nobody has to say so. What was said before stays for later.
  const [hasScreen, hasPrinter, isActive] = [check(place?.hasScreen ?? hasDisplay()), check(place?.hasPrinter ?? !hasDisplay()), check(place?.isActive ?? true)];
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
  hasDisplay() && h("div", { class: "pair" }, h("label", { class: "check" }, hasScreen, t("has-screen")), h("label", { class: "check" }, hasPrinter, t("has-printer"))),
  place && h("label", { class: "check" }, isActive, t("in-use")), h("button", { class: "main" }, t("save"))));
}
