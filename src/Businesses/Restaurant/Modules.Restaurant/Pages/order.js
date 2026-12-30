// One order: the menu on one side, and what was ordered on the other.

import * as api from "../../shared/api.js";
import { count, lineTotal, rupees, toPaisa, toThousandths } from "../../shared/amounts.js";
import { askForApproval, needsApproval } from "../../shared/approval.js";
import { action, field, h, openSheet, say, show } from "../../shared/dom.js";
import { nameOf } from "../../shared/names.js";
import { stepper } from "../../shared/parts.js";
import { explain, t } from "../../shared/words.js";
import { data, extrasOf, findOrder, isShown, isSoldOut, ordersOfTable, readOrders, totalOf } from "./data.js";
import { addLine, attributesOf, changeLine, createLine, dropDraft, findDraft, Gone, hasChanges, keepDrafts, linesOf, removeLine, save, titleData } from "./draft.js";

let lastGroup = null;

// The page that shows this order among others.
const listOf = draft => !draft || attributesOf(draft).table ? "tables" : "others";

export const orderPage = {
  name: "order",
  tabOf: ([orderId]) => listOf(findDraft(orderId)),
  open(page, [orderId]) {
    const draft = findDraft(orderId);
    if (!draft) { location.replace("#/tables"); return null; }
    draft.isOpen = true;

    // Remembered, because an order that was cancelled or joined can no longer say whether it had a table.
    let home = listOf(draft);

    // How many of each dish are in the order, on the dishes that the menu shows.
    let badges = new Map();
    const goBack = () => { location.hash = `#/${home}`; };
    const problem = error => {
      draft.isLeaving = false;
      say(error instanceof Gone ? t(hasChanges(draft) ? "order-gone-unsaved" : "order-gone") : explain(error), "bad");
      if (error instanceof Gone) { dropDraft(draft); goBack(); }
    };

    const search = h("input", { type: "search", placeholder: t("find-dish"), "aria-label": t("find-dish"), autocomplete: "off", oninput: () => renderDishes() });
    const groups = h("div", { class: "groups" });
    const dishes = h("div", { class: "sale-items" });
    const ticket = h("section", { class: "basket", "aria-live": "polite" });
    const toggle = h("button", { type: "button", class: "toggle main", onclick: () => { page.classList.toggle("basket-open"); renderTicket(); } });
    show(page, h("section", { class: "choice-side" }, search, groups, dishes), ticket, toggle);
    renderMenu();
    renderTicket();

    return {
      update(type) {
        if (draft.isLeaving) return;
        if (type === null || !type.startsWith("order.")) renderMenu();
        if (!draft.isNew && !findOrder(draft.orderId)) return problem(new Gone());
        renderTicket();
      },
      close(isRedrawn) {
        // In another language, the same order opens again.
        if (isRedrawn) return;
        draft.isOpen = false;
        keepDrafts();
      },
    };

    function renderMenu() {
      const shown = data.groups.filter(g => g.isActive && data.dishes.some(d => d.groupId === g.groupId && d.isActive));
      if (!shown.some(g => g.groupId === lastGroup)) lastGroup = shown[0]?.groupId ?? null;
      show(groups, shown.map(g => h("button", { type: "button", "aria-pressed": g.groupId === lastGroup ? "true" : "false", onclick: () => {
        lastGroup = g.groupId;
        search.value = "";
        renderMenu();
      } }, g.name)));
      renderDishes();
    }

    function renderDishes() {
      const words = search.value.toLowerCase().split(/\s+/).filter(w => w);
      const all = data.dishes.filter(isShown);
      const found = words.length ? all.filter(d => words.every(w => `${d.code} ${d.name}`.toLowerCase().includes(w))) : all.filter(d => d.groupId === lastGroup);
      groups.classList.toggle("searching", words.length > 0);
      badges = new Map(found.map(dish => [dish.itemId, h("b", { class: "sale-item-count" })]));
      renderBadges();
      show(dishes, found.map(dish => {
        const isGone = dish.sizes.every(size => isSoldOut(dish, size));
        return h("button", { type: "button", class: "sale-item", disabled: isGone, onclick: () => choose(dish) },
          h("strong", {}, dish.name), h("span", {}, isGone ? t("sold-out") : priceOf(dish)), badges.get(dish.itemId));
      }),
      found.length === 0 && h("p", { class: "empty" }, all.length ? t("nothing-found") : [t("empty-menu"), " ", api.person().role === "Owner" && t("empty-menu-owner")]));
    }

    function renderBadges() {
      for (const [itemId, badge] of badges) {
        const ordered = linesOf(draft).filter(line => line.itemId === itemId).reduce((sum, line) => sum + toThousandths(line.quantity), 0);
        badge.hidden = ordered === 0;
        badge.textContent = count(ordered / 1000);
      }
    }

    function choose(dish) {
      const extras = data.extras.filter(e => e.isActive && e.groupIds.includes(dish.groupId));
      if (dish.sizes.length === 1 && extras.length === 0) {
        addLine(draft, createLine(dish, dish.sizes[0], [], 1, null));
        return renderTicket();
      }
      openDish(dish, extras);
    }

    function openDish(dish, extras) {
      let quantity = 1;
      const sizes = dish.sizes.map(size => ({ size, isGone: isSoldOut(dish, size), input: h("input", { type: "radio", name: "size", onchange: () => update() }) }));
      for (const { isGone, input } of sizes) input.disabled = isGone;
      sizes.find(s => !s.isGone).input.checked = true;
      const options = extras.map(extra => ({ extra, input: h("input", { type: "checkbox", onchange: () => update() }) }));
      const note = h("input", { maxlength: 200, placeholder: t("note-example"), autocomplete: "off" });
      const amount = h("output", { class: "amount" });
      const add = h("button", { class: "main" });
      const chosen = () => createLine(dish, sizes.find(s => s.input.checked).size, options.filter(o => o.input.checked).map(o => o.extra), quantity, note.value.trim());
      const update = () => { amount.textContent = quantity; show(add, `${t("add")} · ${rupees(lineTotal(chosen()))}`); };
      const step = by => () => { quantity = Math.max(1, quantity + by); update(); };
      update();

      openSheet(dish.name, close => h("form", { onsubmit: action(async () => { addLine(draft, chosen()); close(); renderTicket(); }, problem) },
        dish.sizes.length > 1 && h("fieldset", {}, h("legend", {}, t("size")), h("div", { class: "segments" },
          sizes.map(({ size, isGone, input }) => h("label", {}, input, h("span", {}, size.name, h("small", {}, isGone ? t("sold-out") : rupees(toPaisa(size.price)))))))),
        extras.length > 0 && h("fieldset", {}, h("legend", {}, t("extras")), h("div", { class: "segments" },
          options.map(({ extra, input }) => h("label", {}, input, h("span", {}, extra.name, toPaisa(extra.price) > 0 && h("small", {}, rupees(toPaisa(extra.price), "+ "))))))),
        field(t("note"), note),
        h("div", { class: "sheet-foot" }, stepper(amount, step(-1), step(1)), add)));
    }

    function renderTicket() {
      const lines = linesOf(draft);
      const { table, customer } = titleData(draft);
      home = listOf(draft);
      const waiter = nameOf(attributesOf(draft).waiter);
      const content = findOrder(draft.orderId)?.content ?? draft;
      show(ticket,
        h("div", { class: "basket-head" },
          h("button", { type: "button", class: "quiet round", "aria-label": t("back"), onclick: () => goBack() }, "←"),
          h("div", {}, h("h1", {}, table ? t("table", { name: table.name }) : customer ?? t(content.channel)),
            h("small", {}, [waiter && t("served-by", { name: waiter }), content.fulfilment.address].filter(part => part).join(" · ")))),
        h("ul", { class: "lines" }, lines.map(line => h("li", { class: line.isNew || draft.edited[line.lineId] ? "new" : null },
          h("button", { type: "button", onclick: () => openLine(line) },
            h("span", { class: "line-count" }, count(line.quantity)),
            h("span", { class: "line-name" }, line.name, line.attributes?.note && h("small", {}, line.attributes.note),
              line.isNew && h("small", {}, rupees(lineTotal(line)), " · ", h("span", { class: "is-new" }, t("new-line"))),
              line.isNew && isSoldOut(line, { sizeId: line.variantId }) && h("small", { class: "is-gone" }, t("sold-out"))),
            !line.isNew && h("span", { class: "line-total" }, rupees(lineTotal(line)))),
          line.isNew && h("div", { class: "line-steps", dir: "ltr" },
            h("button", { type: "button", "aria-label": `${t("less")}: ${line.name}`, onclick: () => stepLine(line, -1) }, "−"),
            h("button", { type: "button", "aria-label": `${t("more")}: ${line.name}`, onclick: () => stepLine(line, 1) }, "+"))))),
        lines.length === 0 && h("p", { class: "empty" }, t("order-empty")),
        h("div", { class: "basket-foot" },
          h("p", { class: "total" }, h("span", {}, t("total")), h("strong", {}, rupees(totalOf(lines)))),
          h("div", { class: draft.isNew ? "alone" : "pair" },
            h("button", { type: "button", class: hasChanges(draft) || draft.isNew ? "main" : null, disabled: lines.length === 0 || !hasChanges(draft), onclick: action(saveOrder, problem) },
              t(isSent() ? "send-order" : "save-order")),
            !draft.isNew && h("button", { type: "button", class: hasChanges(draft) ? null : "main", disabled: lines.length === 0, onclick: goToPay }, t("pay"))),
          !draft.isNew && h("div", { class: "pair" },
            h("button", { type: "button", onclick: moveOrJoin }, t("move")),
            h("button", { type: "button", onclick: cancelOrder }, t("cancel-order")))));
      show(toggle, page.classList.contains("basket-open") ? t("show-menu") : `${t("show-order")} · ${rupees(totalOf(lines))}`);
      renderBadges();
    }

    // Only for what was not sent yet. Taking away what the kitchen may have begun needs more than a tap.
    function stepLine({ lineId }, by) {
      const thousandths = toThousandths(draft.added.find(line => line.lineId === lineId)?.quantity ?? "0") + by * 1000;
      if (thousandths > 0) changeLine(draft, lineId, { quantity: count(thousandths / 1000) });
      else removeLine(draft, lineId);
      renderTicket();
    }

    function goToPay() {
      if (hasChanges(draft)) return say(t("save-first"), "bad");
      location.hash = `#/pay/${draft.orderId}`;
    }

    async function saveOrder() {
      const run = async (send, reason) => {
        const isMerged = await save(draft, send, reason);
        say(t(isMerged ? "order-merged" : isSent() ? "order-sent" : "order-saved"));
        renderTicket();
      };
      try { await run(); } catch (error) {
        if (!needsApproval(error)) throw error;
        askToTakeOff(run, problem);
      }
    }

    function openLine(line) {
      let quantity = Number(line.quantity);
      const amount = h("output", { class: "amount" }, count(quantity));
      const step = by => () => { quantity = Math.max(1, quantity + by); amount.textContent = count(quantity); };
      const note = h("input", { maxlength: 200, value: line.attributes?.note ?? "", autocomplete: "off" });
      openSheet(line.name, close => h("form", { onsubmit: action(async () => {
        const { note: _, ...others } = line.attributes ?? {};
        const attributes = note.value.trim() ? { ...others, note: note.value.trim() } : others;
        const change = {};
        if (count(quantity) !== count(line.quantity)) change.quantity = count(quantity);
        if ((line.attributes?.note ?? "") !== note.value.trim()) change.attributes = Object.keys(attributes).length ? attributes : null;
        if (Object.keys(change).length) changeLine(draft, line.lineId, change);
        close();
        renderTicket();
      }, problem) }, field(t("note"), note),
      h("div", { class: "sheet-foot" }, stepper(amount, step(-1), step(1)),
        h("button", { type: "button", class: "danger", onclick: () => { removeLine(draft, line.lineId); close(); renderTicket(); } }, t("remove")),
        h("button", { class: "main" }, t("change")))));
    }

    function moveOrJoin() {
      if (hasChanges(draft)) return say(t("save-first"), "bad");
      const free = data.tables.filter(table => table.isActive && ordersOfTable(table.tableId).length === 0);
      const others = data.orders.filter(o => o.content.orderId !== draft.orderId);
      const titleOf = o => {
        const table = data.tables.find(one => one.tableId === o.content.attributes?.table);
        return table ? t("table", { name: table.name }) : o.content.attributes?.customer ?? t(o.content.channel);
      };
      openSheet(t("move"), close => [
        h("p", { class: "hint" }, t("move-explain")),
        free.length > 0 && h("fieldset", {}, h("legend", {}, t("move-to")), h("div", { class: "table-choices" }, free.map(table =>
          h("button", { type: "button", onclick: action(async () => {
            draft.attributes.table = table.tableId;
            try { await save(draft); } catch (error) { delete draft.attributes.table; throw error; }
            close();
            say(t("moved", { name: t("table", { name: table.name }) }));
            renderTicket();
          }, problem) }, table.name)))),
        others.length > 0 && h("fieldset", {}, h("legend", {}, t("join-with")), h("div", { class: "choices" }, others.map(o =>
          h("button", { type: "button", onclick: () => { close(); confirmJoin(o, titleOf(o)); } },
            h("strong", {}, titleOf(o)), h("span", {}, rupees(totalOf(o.content.lines))))))),
      ], { wide: true });
    }

    function confirmJoin(other, name) {
      const text = o => o.content.lines.map(l => h("li", {}, `${count(l.quantity)} × ${l.name}`));
      openSheet(t("join-with"), close => h("form", { onsubmit: action(async () => {
        draft.isLeaving = true;
        const from = findOrder(draft.orderId);
        const into = findOrder(other.content.orderId) ?? other;
        if (!from) throw new Gone();
        await api.send("JoinOrders", { intoOrderId: into.content.orderId, intoVersion: into.version, fromOrderId: from.content.orderId, fromVersion: from.version });
        close();
        await readOrders();
        dropDraft(draft);
        say(t("joined", { name }));
        location.hash = `#/order/${into.content.orderId}`;
      }, problem) }, h("p", {}, t("join-sure", { name })), h("ul", { class: "plain" }, text(findOrder(draft.orderId))), h("button", { class: "main" }, t("join"))));
    }

    function cancelOrder() {
      const reason = h("input", { required: true, maxlength: 200, autocomplete: "off" });
      openSheet(t("cancel-order"), close => h("form", { onsubmit: action(async () => {
        const run = async (send, why) => {
          draft.isLeaving = true;
          try {
            await send("ChangeFulfilment", { orderId: draft.orderId, status: "Cancelled", cashHolderId: null, reason: why });
          } catch (error) { draft.isLeaving = false; throw error; }
          await readOrders();
          goBack();
          dropDraft(draft);
          say(t("order-cancelled"));
        };
        try { await run(api.send, reason.value.trim()); } catch (error) {
          if (!needsApproval(error)) throw error;
          askToTakeOff(run, problem, reason.value.trim());
        }
        close();
      }, problem) }, field(t("cancel-why"), reason), h("button", { class: "danger" }, t("cancel-order"))));
    }
  },
};

// What the kitchen has already started is only taken away with a reason and a manager.
const askToTakeOff = (work, onProblem, givenReason) => askForApproval({
  staff: data.site.staff, work, onProblem, givenReason,
  words: { title: "approval", explain: "approval-explain", why: "approval-why", go: "approval-go" },
});

// Once there is a kitchen or a bar, saving an order also tells them.
const isSent = () => data.places.some(p => p.isActive);

function priceOf(dish) {
  const prices = dish.sizes.map(s => toPaisa(s.price));
  const lowest = rupees(Math.min(...prices));
  return prices.length > 1 ? t("from", { price: lowest }) : lowest;
}
