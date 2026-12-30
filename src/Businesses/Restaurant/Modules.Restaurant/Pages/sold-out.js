// What cannot be ordered at the moment. Whoever cooks notices it first, so everybody may switch it.

import * as api from "../../shared/api.js";
import { action, h, openSheet, say, show } from "../../shared/dom.js";
import { explain, t } from "../../shared/words.js";
import { data, findSoldOut, isShown, isSoldOut, readSoldOut } from "./data.js";

const problem = error => say(explain(error), "bad");

export function soldOutWords() {
  const count = data.dishes.filter(isShown).filter(d => d.sizes.some(s => isSoldOut(d, s))).length;
  return count ? `${t("availability")} · ${count}` : t("availability");
}

export const soldOutButton = () => h("button", { type: "button", onclick: openSoldOut }, soldOutWords());

export function openSoldOut() {
  const search = h("input", { type: "search", placeholder: t("find-dish"), "aria-label": t("find-dish"), autocomplete: "off", oninput: () => { find(); render(); } });
  const list = h("div", { class: "rows" });
  let found = [];
  find();
  render();
  openSheet(t("availability"), () => [h("p", { class: "hint" }, t("sold-out.explain")), search, list], { wide: true });

  // Only when somebody searches. If a row moved away when it is switched, the next tap would hit another one.
  function find() {
    const words = search.value.toLowerCase().split(/\s+/).filter(w => w);
    const isGone = dish => dish.sizes.some(s => isSoldOut(dish, s));

    // What is sold out comes first, because that is what somebody wants to bring back.
    found = data.dishes.filter(d => isShown(d) && words.every(w => `${d.code} ${d.name}`.toLowerCase().includes(w))).sort((a, b) => isGone(b) - isGone(a));
  }

  function render() {
    show(list, found.length === 0 && h("p", { class: "empty" }, t("nothing-found")), found.flatMap(dish => [
      row(dish, null, dish.name),

      // While all of it is gone, single sizes make no difference.
      ...dish.sizes.length > 1 && !findSoldOut(dish) ? dish.sizes.map(size => row(dish, size, `${dish.name}, ${size.name}`)) : [],
    ]));
  }

  function row(dish, size, name) {
    const gone = findSoldOut(dish, size);
    const change = availability => action(async () => {
      await api.send("ChangeAvailability", { itemId: dish.itemId, variantId: size?.sizeId ?? null, availability });
      await readSoldOut();
      render();
    }, problem);
    return h("div", { class: "row switch", "data-dish": name },
      h("div", {}, h("strong", {}, name), gone && h("small", {}, t(gone.until ? "sold-out.today" : "sold-out.until-back"))),
      gone
        ? h("button", { type: "button", class: "main", onclick: change("Available") }, t("sold-out.back"))
        : h("div", { class: "pair" },
          h("button", { type: "button", onclick: change("SoldOutToday") }, t("sold-out.today")),
          h("button", { type: "button", onclick: change("SoldOut") }, t("sold-out.until-back"))));
  }
}
