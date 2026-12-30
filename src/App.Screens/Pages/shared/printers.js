// Where the receipts of this device come out, and which printer needs help.

import * as api from "./api.js";
import { h, openSheet, show } from "./dom.js";
import { t } from "./words.js";

let latest = null;

/** The newest list is remembered, so that a receipt does not have to wait for it. */
export const readPrinters = () => (latest = api.ask("ReadPrinters"));

/** Where the receipts of this device come out by themselves, or undefined if its browser has to print them. */
export async function ownPrinter() {
  const { stations } = await (latest ?? readPrinters()).catch(() => readPrinters());
  return stations.find(s => s.deviceId === api.device().deviceId);
}

// A line under the header while a printer needs help. Whoever stands next to it can do something about it.
export function printerState() {
  let broken = [];
  const line = h("button", { type: "button", class: "printer-state", hidden: true, onclick: () => explainProblems(broken) });
  const update = async () => {
    broken = (await readPrinters()).printers.filter(p => p.problem);
    line.hidden = broken.length === 0;
    show(line, broken.map(p => h("span", {}, "⚠ ", h("bdi", {}, p.name), ": ", t(`printer.${p.problem}`))));
  };
  update().catch(() => {});
  const timer = setInterval(() => update().catch(() => {}), 5000);
  return { line, stop: () => { clearInterval(timer); latest = null; } };
}

function explainProblems(broken) {
  openSheet(t("printers"), () => h("div", { class: "facts" }, broken.map(p => h("section", {},
    h("h3", {}, h("bdi", {}, p.name), ": ", t(`printer.${p.problem}`)), h("p", {}, t(`printer.${p.problem}.do`))))));
}
