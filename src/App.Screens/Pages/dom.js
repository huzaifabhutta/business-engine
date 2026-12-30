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

// Only a name. Nothing is loaded from there.
const Drawing = "http://www.w3.org/2000/svg";

// The same for drawings.
export function svg(tag, attributes = {}, ...children) {
  const element = document.createElementNS(Drawing, tag);
  for (const [name, value] of Object.entries(attributes)) if (value !== null) element.setAttribute(name, value);
  add(element, children);
  return element;
}

export function add(parent, children) {
  for (const child of [children].flat(Infinity)) {
    if (child === null || child === undefined || child === false) continue;
    parent.append(child instanceof Node ? child : document.createTextNode(String(child)));
  }
}

// A press only counts when the button is still the same one as the finger is lifted.
// So a place under a finger is not drawn again until the finger is gone.
let pressed = null;
const waiting = new Map();
const patient = [];

function release() {
  pressed = null;
  const places = [...waiting];
  waiting.clear();
  for (const [place, children] of places) show(place, ...children);
  for (const goOn of patient.splice(0)) goOn();
}

// Whoever draws everything new, and goes on working with it, has to wait until it can really hang there.
export const untilReleased = () => pressed ? new Promise(goOn => patient.push(goOn)) : Promise.resolve();

// After a touch, the browser reports the click a moment later than the lifted finger.
const releaseSoon = () => { const lifted = pressed; setTimeout(() => { if (pressed === lifted) release(); }, 100); };

window.addEventListener("pointerdown", event => { pressed = event.target; }, true);
window.addEventListener("pointerup", releaseSoon, true);
window.addEventListener("pointercancel", releaseSoon, true);
window.addEventListener("blur", release);

// What the button itself does is drawn at once. What had to wait follows.
window.addEventListener("click", () => { pressed = null; setTimeout(release); }, true);

export function show(parent, ...children) {
  if (pressed && parent.contains(pressed)) return void waiting.set(parent, children);
  clear(parent);
  add(parent, children);
}

// Another page begins, in a place of its own. An answer that comes too late draws into the old place, where nobody sees it.
export function turnTo(old, name) {
  const page = h("main", { class: `page page-${name}` });
  old.replaceWith(page);
  return page;
}

// A page whose files are only loaded when it is opened. Until then, it is closed again if another one opens meanwhile.
export function openedLater(entry, load, onProblem) {
  return {
    ...entry,
    open(place, args) {
      let opened = null;
      let isWanted = true;
      const ready = load().then(page => { if (isWanted) opened = page.open(place, args) ?? null; }).catch(problem => { if (isWanted) onProblem(problem); });
      return {
        update: async change => { await ready; return opened?.update?.(change); },
        close: () => { isWanted = false; opened?.close?.(); },
        release: () => { isWanted = false; opened?.release?.(); },
      };
    },
  };
}

// Empties a place at once, and forgets what was waiting to be drawn there.
export function clear(parent) {
  waiting.delete(parent);
  parent.replaceChildren();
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
