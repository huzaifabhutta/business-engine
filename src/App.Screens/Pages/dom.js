// Builds elements. Text is always added as text, so nothing that a person typed can become part of the page.

export function h(tag, attributes = {}, ...children) {
  const element = document.createElement(tag);
  for (const [name, value] of Object.entries(attributes ?? {})) {
    if (value === null || value === undefined || value === false) continue;
    if (name.startsWith("on")) element.addEventListener(name.slice(2), value);
    else if (name === "value" || name === "checked" || name === "disabled" || name === "selected") element[name] = value;
    else element.setAttribute(name, value === true ? "" : value);
  }
  add(element, children);
  return element;
}

export function add(parent, children) {
  for (const child of [children].flat(Infinity)) {
    if (child === null || child === undefined || child === false) continue;
    parent.append(child instanceof Node ? child : document.createTextNode(String(child)));
  }
}

export function show(parent, ...children) {
  parent.replaceChildren();
  add(parent, children);
}

// A sheet over the page. Escape and a tap next to it close it.
export function openSheet(title, content, { wide = false } = {}) {
  const close = () => { dialog.close(); };
  const heading = h("h2", { id: "sheet-title" }, title);
  const dialog = h("dialog", { class: wide ? "sheet wide" : "sheet", "aria-labelledby": "sheet-title" },
    h("div", { class: "sheet-head" }, heading, h("button", { class: "quiet round", type: "button", "aria-label": "✕", onclick: close }, "✕")),
    h("div", { class: "sheet-body" }, content(close)));
  dialog.addEventListener("click", event => { if (event.target === dialog) close(); });
  dialog.addEventListener("close", () => dialog.remove());
  document.body.append(dialog);
  dialog.showModal();
  return close;
}

export function say(text, kind = "good") {
  const message = h("p", { class: `message ${kind}` }, text);
  // Only the newest one. A pile of old messages would cover the page.
  const place = document.getElementById("messages");
  place.replaceChildren(message);

  // Shown again each time, because the last one to be shown lies on top, also over an open sheet.
  place.hidePopover();
  place.showPopover();
  setTimeout(() => message.remove(), kind === "bad" ? 9000 : 4500);
}

export function field(label, input, hint) {
  return h("label", { class: "field" }, h("span", {}, label), input, hint && h("small", {}, hint));
}

// Runs what a button does. The button stays off until it is done, so a double tap cannot do it twice.
export function action(run, onProblem) {
  return async event => {
    event.preventDefault();
    const button = event.submitter ?? event.currentTarget;
    if (button.disabled) return;
    button.disabled = true;
    try { await run(event); } catch (problem) { onProblem(problem); } finally { button.disabled = false; }
  };
}
