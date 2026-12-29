// One bar for each day. It shows the same amounts as the table below it, so whoever cannot see it misses nothing.

import { rupees } from "./amounts.js";
import { h } from "./dom.js";
import { addDays, dayText } from "./parts.js";

// More bars than this are too thin to touch.
const MostDays = 92;

// "amounts" holds the paisa of each day that has any. Days without sales are shown too, as nothing. Null when a chart says nothing.
export function dayChart({ title, from, to, amounts, chosen, choose }) {
  const days = [];
  for (let day = from; day <= to && days.length <= MostDays; day = addDays(day, 1)) days.push({ day, amount: amounts.get(day) ?? 0 });
  if (days.length < 2 || days.length > MostDays) return null;
  const [low, high] = [Math.min(0, ...days.map(d => d.amount)), Math.max(0, ...days.map(d => d.amount))];
  if (low === high) return null;
  const step = stepFor(high - low);
  const [bottom, top] = [Math.floor(low / step) * step, Math.ceil(high / step) * step];
  const part = amount => `${amount / (top - bottom) * 100}%`;

  const lines = [];
  for (let at = bottom; at <= top; at += step) {
    const line = h("div", { class: at === 0 ? "line zero" : "line" }, h("span", {}, rupees(at)));
    line.style.bottom = part(at - bottom);
    lines.push(line);
  }

  const best = days.reduce((most, one) => one.amount > most.amount ? one : most);
  let at = Math.max(0, days.findIndex(d => d.day === (chosen ?? best.day)));
  const readout = h("output", {});
  const each = Math.ceil(days.length / 8);
  const bars = days.map(({ day, amount }, i) => {
    const bar = h("i", { class: amount < 0 ? "below" : null });
    bar.style.height = part(Math.abs(amount));
    bar.style.bottom = part(Math.min(0, amount) - bottom);
    return h("div", { class: "day", onclick: () => pick(i), onpointerenter: event => { if (event.pointerType === "mouse") pick(i); } },
      bar, i % each === 0 && h("small", {}, dayText(day).slice(0, 2), h("span", {}, dayText(day).slice(2, 5))));
  });
  const plot = h("div", { class: "plot", dir: "ltr", tabindex: 0, role: "group", "aria-label": title, onkeydown: event => {
    const by = { ArrowLeft: -1, ArrowRight: 1 }[event.key];
    if (by) { event.preventDefault(); pick(Math.min(days.length - 1, Math.max(0, at + by))); }
  } }, h("div", { class: "area" }, lines, h("div", { class: "days" }, bars)));
  pick(at, true);
  return h("figure", { class: "chart" }, h("figcaption", {}, h("strong", {}, title), readout), plot);

  function pick(i, isFirst = false) {
    bars[at].classList.remove("chosen");
    at = i;
    bars[at].classList.add("chosen");
    readout.replaceChildren(h("b", {}, rupees(days[at].amount)), h("bdi", {}, dayText(days[at].day)));
    if (!isFirst) choose(days[at].day);
  }
}

// Round numbers, and at most five lines.
function stepFor(range) {
  const unit = 10 ** Math.floor(Math.log10(range));
  return [.25, .5, 1, 2, 2.5, 5, 10].map(times => Math.max(100, Math.round(times * unit))).find(step => range / step <= 4);
}
