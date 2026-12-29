// The number pad for touch screens. Whoever has a keyboard types into the same field.

import { h } from "./dom.js";
import { t } from "./words.js";

// "last" stands at the end of the lowest row: digits as text, or a button.
export function keypad(input, longest, last) {
  // A key replaces what is selected, as on a keyboard.
  const isSelected = () => input.value !== "" && input.selectionStart === 0 && input.selectionEnd === input.value.length;
  const change = value => {
    if (value.length > longest) return;
    input.value = value;
    input.dispatchEvent(new Event("input"));
  };
  const key = digits => h("button", { type: "button", onclick: () => change((isSelected() ? "" : input.value) + digits) }, digits);

  // The field keeps the focus, so that Enter still means "go on".
  return h("div", { class: "keys", dir: "ltr", onmousedown: event => { if (event.target.type === "button") event.preventDefault(); } },
    ["1", "2", "3", "4", "5", "6", "7", "8", "9"].map(key),
    h("button", { type: "button", "aria-label": t("remove"), onclick: () => change(isSelected() ? "" : input.value.slice(0, -1)) }, "⌫"),
    key("0"), typeof last === "string" ? key(last) : last);
}
