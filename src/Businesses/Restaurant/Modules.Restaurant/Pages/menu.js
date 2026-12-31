// The owner changes the menu here.

import * as api from "../../shared/api.js";
import { count, fromPaisa, rupees, toPaisa } from "../../shared/amounts.js";
import { action, field, h, openSheet, say, show } from "../../shared/dom.js";
import { colorOf, names, secondNameOf } from "../../shared/parts.js";
import { presentation } from "../../shared/presentation.js";
import { explain, t } from "../../shared/words.js";
import { data, placeOf, refresh } from "./data.js";
import { dishPicture, forgetPictures } from "./dish-pictures.js";

const problem = error => say(error.isWrongPrice ? t("price-wrong") : explain(error), "bad");
const Colors = ["Red", "Gray", "Yellow", "Green", "Teal", "Pink"];
const nextPosition = list => Math.max(0, ...list.map(one => one.position)) + 1;

export const menuPage = {
  name: "menu",
  title: "menu",
  needs: "items.manage",
  open(page) {
    const search = h("input", { type: "search", placeholder: t("find-dish"), "aria-label": t("find-dish"), autocomplete: "off", oninput: () => renderList() });
    const list = h("div", { class: "menu-list" });
    const buttons = h("div", { class: "actions" });
    show(page, h("div", { class: "menu-head" }, search, buttons), list);
    render();
    return { update: type => {
      if (type !== null && type.startsWith("order.")) return;
      if (type === null || type === "item.picture-changed") forgetPictures();
      render();
    } };

    function render() {
      show(buttons,
        h("button", { type: "button", onclick: () => editGroup() }, t("new-group")),
        data.groups.length > 0 && h("button", { type: "button", class: "main", onclick: () => editDish().catch(problem) }, t("new-dish")),
        data.groups.length > 0 && h("button", { type: "button", onclick: () => editExtra() }, t("new-extra")));
      search.hidden = data.dishes.length === 0;
      renderList();
    }

    function renderList() {
      const words = search.value.toLowerCase().split(/\s+/).filter(word => word);
      const isFound = one => words.every(word => `${one.code ?? ""} ${one.name} ${secondNameOf(one) ?? ""}`.toLowerCase().includes(word));
      const dishesOf = group => data.dishes.filter(d => d.groupId === group.groupId && isFound(d));
      const groups = data.groups.filter(group => words.length === 0 || dishesOf(group).length > 0);
      const extras = data.extras.filter(isFound);
      show(list, words.length > 0 && groups.length + extras.length === 0 && h("p", { class: "empty" }, t("no-dish-found")),
      groups.map(group => h("section", { class: group.isActive ? null : "off" },
        h("h1", {}, group.color && h("span", { class: `swatch${colorOf(group.color)}` }), group.color && " ", group.name, group.secondName && [" · ", h("bdi", {}, group.secondName)], " ", h("button", { type: "button", class: "quiet", onclick: () => editGroup(group) }, t("change")), !group.isActive && h("span", { class: "badge" }, t("hidden")),
          group.isActive && data.places.length > 0 && !placeOf(group.groupId) && h("span", { class: "badge" }, t("no-place"))),
        h("div", { class: "rows" }, dishesOf(group).map(dish =>
          h("button", { type: "button", class: dish.isActive ? "row" : "row off", onclick: () => editDish(dish).catch(problem) },
            h("span", { class: "with-picture" }, dishPicture(dish.itemId), h("strong", {}, names(dish.name, secondNameOf(dish)))), h("span", { class: "prices" }, dish.sizes.map(s => h("span", {}, s.name && `${s.name} `, h("b", {}, rupees(toPaisa(s.price))))))))))),
      extras.length > 0 && h("section", {}, h("h1", {}, t("extras")), h("div", { class: "rows" }, extras.map(extra =>
        h("button", { type: "button", class: extra.isActive ? "row" : "row off", onclick: () => editExtra(extra) },
          h("strong", {}, extra.name), h("span", { class: "prices" }, data.groups.filter(g => extra.groupIds.includes(g.groupId)).map(g => g.name).join(", "), " ", h("b", {}, rupees(toPaisa(extra.price)))))))));
    }
  },
};

function readPrice(input) {
  const paisa = toPaisa(input.value.replaceAll(",", ""));
  if (paisa === null || paisa < 0) {
    input.focus();
    throw Object.assign(new Error("price"), { isWrongPrice: true });
  }
  return fromPaisa(paisa);
}

// An empty one is not zero: nobody knows it.
const readCost = input => input.value.trim() === "" ? null : readPrice(input);

const priceInput = price => h("input", { required: true, inputmode: "decimal", dir: "ltr", maxlength: 12, value: price ? count(price) : "", autocomplete: "off", "aria-label": t("price"), placeholder: "0" });

async function saved(close) {
  await refresh(null);
  close();
  say(t("saved"));
}

const secondNameInput = value => h("input", { maxlength: 60, value: value ?? "", autocomplete: "off", dir: "auto" });

function editGroup(group) {
  const name = h("input", { required: true, maxlength: 60, value: group?.name ?? "", autocomplete: "off" });
  const secondName = secondNameInput(group?.secondName);
  const isActive = h("input", { type: "checkbox", checked: group?.isActive ?? true });
  let color = group?.color ?? null;
  const colors = h("fieldset", {}, h("legend", {}, t("color")), h("div", { class: "segments" }, [null, ...Colors].map(one => h("label", {},
    h("input", { type: "radio", name: "color", checked: one === color, onchange: () => { color = one; } }), h("span", { class: colorOf(one).trim() || null }, t(`color.${one ?? "None"}`))))));
  openSheet(group?.name ?? t("new-group"), close => h("form", { onsubmit: action(async () => {
    await api.send("restaurant.SaveMenuGroup", { group: { groupId: group?.groupId ?? api.newId(), name: name.value, position: group?.position ?? nextPosition(data.groups), isActive: isActive.checked, secondName: secondName.value.trim() || null, color } });
    await saved(close);
  }, problem) }, field(t("name"), name), field(t("second-name"), secondName), colors, h("label", { class: "check" }, isActive, t("is-shown")), h("button", { class: "main" }, t("save"))));
}

async function editDish(dish) {
  // Costs are not in the menu, because every tablet reads that.
  const costs = new Map(dish ? (await api.ask("restaurant.ReadCosts")).map(c => [c.sizeId, c.cost]) : []);
  const itemId = dish?.itemId ?? api.newId();
  const name = h("input", { required: true, maxlength: 60, value: dish?.name ?? "", autocomplete: "off" });
  const secondName = secondNameInput(secondNameOf(dish));
  const usedCodes = [...data.items.values()].map(i => i.code);
  const nextCode = String(Math.max(0, ...usedCodes.filter(c => /^\d{1,6}$/.test(c)).map(Number)) + 1);
  const code = h("input", { required: true, maxlength: 20, value: dish?.code ?? nextCode, autocomplete: "off", dir: "ltr" });
  const group = h("select", {}, data.groups.map(g => h("option", { value: g.groupId, selected: g.groupId === dish?.groupId }, g.name)));
  const categories = [...new Set([...(dish ? [dish.taxCategory] : []), ...data.site.taxCategories])];
  const category = h("select", {}, categories.map(c => h("option", { value: c, selected: c === dish?.taxCategory }, c)));
  const includesTax = h("input", { type: "checkbox", checked: dish?.includesTax ?? false });
  const isActive = h("input", { type: "checkbox", checked: dish?.isActive ?? true });
  const sizes = h("div", { class: "sizes" });
  const addSize = size => {
    const row = h("div", { class: "size-row" },
      h("input", { maxlength: 60, value: size?.name ?? "", placeholder: t("size"), "aria-label": t("size"), autocomplete: "off" }), priceInput(size?.price),
      h("button", { type: "button", class: "quiet round", "aria-label": t("remove"), onclick: () => { if (sizes.children.length > 1) row.remove(); } }, "✕"));
    row.sizeId = size?.sizeId ?? api.newId();
    const cost = costs.get(row.sizeId);
    row.cost = h("input", { inputmode: "decimal", dir: "ltr", maxlength: 12, value: cost === undefined ? "" : count(cost), autocomplete: "off" });
    row.append(h("label", { class: "cost" }, t("cost"), row.cost));
    sizes.append(row);
  };
  (dish?.sizes ?? [null]).forEach(addSize);
  const forGuests = presentation(dish?.itemId ?? null);

  openSheet(dish?.name ?? t("new-dish"), close => h("form", { onsubmit: action(async () => {
    const all = [...sizes.children].map(row => ({ sizeId: row.sizeId, name: row.children[0].value.trim() || null, price: readPrice(row.children[1]) }));
    const typed = [...sizes.children].map(row => ({ sizeId: row.sizeId, cost: readCost(row.cost) }));
    const newCosts = typed.filter(c => (c.cost === null ? null : toPaisa(c.cost)) !== (costs.has(c.sizeId) ? toPaisa(costs.get(c.sizeId)) : null));
    const newItem = {
      itemId, code: code.value.trim(), name: name.value.trim(), unit: dish?.unit ?? "piece", taxCategory: category.value,
      // The engine treats a price below that of the item as a discount, so the item has the lowest of all sizes.
      price: fromPaisa(Math.min(...all.map(s => toPaisa(s.price)))), priceBasis: includesTax.checked ? "IncludesTax" : "ExcludesTax",
      isStockTracked: dish?.isStockTracked ?? false, isActive: true, attributes: { ...dish?.attributes, "second-name": secondName.value.trim() },
    };
    await api.send("SaveItem", { item: newItem });
    const place = dish?.groupId === group.value ? dish.position : nextPosition(data.dishes.filter(d => d.groupId === group.value));
    await api.send("restaurant.SaveDish", { dish: { itemId, groupId: group.value, position: place, isActive: isActive.checked, sizes: all } });
    if (newCosts.length > 0) await api.send("restaurant.SaveCosts", { itemId, costs: newCosts });
    await forGuests.save(itemId);
    await saved(close);
  }, problem) },
  field(t("name"), name), field(t("second-name"), secondName), h("div", { class: "pair" }, field(t("part"), group), field(t("code"), code)),
  h("fieldset", {}, h("legend", {}, t("sizes")), sizes, h("small", {}, t("sizes-hint")), h("small", {}, t("cost-hint")), h("button", { type: "button", onclick: () => addSize(null) }, t("add-size"))),
  h("div", { class: "pair" }, field(t("tax-category"), category), h("label", { class: "check" }, includesTax, t("includes-tax"))),
  forGuests.element,
  dish && h("label", { class: "check" }, isActive, t("is-shown")),
  h("button", { class: "main" }, t("save"))));
}

function editExtra(extra) {
  const name = h("input", { required: true, maxlength: 60, value: extra?.name ?? "", autocomplete: "off" });
  const price = priceInput(extra?.price);
  const isActive = h("input", { type: "checkbox", checked: extra?.isActive ?? true });
  const groups = data.groups.map(g => ({ id: g.groupId, name: g.name, input: h("input", { type: "checkbox", checked: extra?.groupIds.includes(g.groupId) ?? false }) }));
  openSheet(extra?.name ?? t("new-extra"), close => h("form", { onsubmit: action(async () => {
    await api.send("restaurant.SaveExtra", { extra: {
      extraId: extra?.extraId ?? api.newId(), name: name.value, price: readPrice(price), isActive: isActive.checked, groupIds: groups.filter(g => g.input.checked).map(g => g.id),
    } });
    await saved(close);
  }, problem) },
  field(t("name"), name), field(t("price"), price),
  h("fieldset", {}, h("legend", {}, t("offered-with")), h("div", { class: "segments" }, groups.map(g => h("label", {}, g.input, h("span", {}, g.name))))),
  h("label", { class: "check" }, isActive, t("is-shown")), h("button", { class: "main" }, t("save"))));
}
