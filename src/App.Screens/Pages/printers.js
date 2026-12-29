// The printers of the site: which there are, what comes out where, and which of them needs help.

import * as api from "./api.js";
import { action, field, h, openSheet, say, show } from "./dom.js";
import { explain, t } from "./words.js";

const problem = error => say(explain(error), "bad");
const papers = ["80mm", "58mm"];

// What stands before the name of a printer that the main computer knows, because it has no address.
const local = "local:";

let latest = null;
const read = () => (latest = api.ask("ReadPrinters"));

/** Where the receipts of this device come out by themselves, or undefined if its browser has to print them. */
export async function ownPrinter() {
  const { stations } = await (latest ?? read()).catch(() => read());
  return stations.find(s => s.deviceId === api.device().deviceId);
}

// A line under the header while a printer needs help. Whoever stands next to it can do something about it.
export function printerState() {
  let broken = [];
  const line = h("button", { type: "button", class: "printer-state", hidden: true, onclick: () => explainProblems(broken) });
  const update = async () => {
    broken = (await read()).printers.filter(p => p.problem);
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

// "places" are the names of what gets its work on paper, such as a kitchen.
export function printerSettings(places) {
  const list = h("div", { class: "rows" });
  const links = h("div", { class: "fields" });
  let known = null;
  let devices = [];
  let localNames = [];

  const update = async () => {
    [known, devices, localNames] = await Promise.all([read(), api.ask("ListDevices"), api.ask("ListLocalPrinters")]);
    draw();
  };
  const save = async change => {
    // Read again, because someone else may have changed another printer meanwhile.
    const { printers, destinations, stations } = await read();
    await api.send("SavePrinters", change({
      printers: printers.map(({ name, address, paper }) => ({ name, address, paper })), destinations, stations,
    }));
    say(t("saved"));
    await update();
  };
  const section = h("section", { class: "printers" }, h("h1", {}, t("printers")), h("p", { class: "hint" }, t("printers.explain")), list,
    h("div", { class: "actions" }, h("button", { type: "button", onclick: () => edit(null, save, localNames) }, t("printers.add"))), links);
  return { section, update };

  function draw() {
    show(list, known.printers.map(p => h("div", { class: "row" },
      h("div", {}, h("strong", {}, p.name), h("small", {}, p.address.startsWith(local) ? h("bdi", {}, p.address.slice(local.length)) : h("bdi", { dir: "ltr" }, p.address), ` · ${t(`paper.${p.paper}`)}`),
        p.problem && h("small", { class: "warning" }, t(`printer.${p.problem}`))),
      h("button", { type: "button", onclick: action(async () => { await api.send("PrintTestPage", { printer: p.name }); say(t("printers.test-sent")); }, problem) }, t("printers.test")),
      h("button", { type: "button", onclick: () => edit(p, save, localNames) }, t("change")))));
    if (known.printers.length === 0) return void show(links);

    const names = [...new Set([...places(), ...known.destinations.map(d => d.destination)])];
    show(links,
      names.length > 0 && h("h2", {}, t("printers.work")), names.map(name => field(name,
        choose(known.destinations.find(d => d.destination === name)?.printer, printer => save(all => ({
          ...all, destinations: [...all.destinations.filter(d => d.destination !== name), ...printer ? [{ destination: name, printer }] : []],
        }))))),
      h("h2", {}, t("printers.receipts")), h("p", { class: "hint" }, t("printers.receipts-hint")),
      devices.filter(d => d.state === "Approved").map(device));
  }

  function device({ deviceId, name }) {
    const link = known.stations.find(s => s.deviceId === deviceId);
    const change = next => save(all => ({ ...all, stations: [...all.stations.filter(s => s.deviceId !== deviceId), ...next ? [{ deviceId, ...next }] : []] }));
    return h("div", {},
      field(name, choose(link?.printer, printer => change(printer && { printer, hasDrawer: link?.hasDrawer ?? false }))),
      link && h("label", { class: "check" },
        h("input", { type: "checkbox", checked: link.hasDrawer, onchange: event => change({ printer: link.printer, hasDrawer: event.target.checked }).catch(failed) }), t("printers.drawer")));
  }

  function choose(chosen, change) {
    return h("select", { onchange: event => change(event.target.value || null).catch(failed) },
      h("option", { value: "", selected: !chosen }, t("printers.none")),
      known.printers.map(p => h("option", { value: p.name, selected: p.name === chosen }, p.name)));
  }

  // Shows again what is really saved.
  function failed(error) {
    problem(error);
    draw();
  }
}

function edit(printer, save, localNames) {
  const name = h("input", { required: true, maxlength: 40, autocomplete: "off", value: printer?.name ?? "" });
  const address = h("input", { required: true, maxlength: 60, autocomplete: "off", dir: "ltr", placeholder: "192.168.1.50", value: printer?.address.startsWith(local) ? "" : printer?.address ?? "" });
  const addressField = field(t("printers.address"), address, t("printers.address-hint"));

  // One that was removed from the computer is still shown, so that nothing changes by itself.
  const names = [...new Set([...localNames, ...printer?.address.startsWith(local) ? [printer.address.slice(local.length)] : []])];
  const connection = h("select", { onchange: () => choose() }, h("option", { value: "" }, t("printers.network")),
    h("optgroup", { label: t("printers.at-computer") }, names.map(n => h("option", { value: n, selected: local + n === printer?.address }, n))));
  const choose = () => {
    addressField.hidden = connection.value !== "";
    address.required = connection.value === "";
  };
  choose();
  const paper = h("select", {}, papers.map(size => h("option", { value: size, selected: size === printer?.paper }, t(`paper.${size}`))));
  openSheet(printer?.name ?? t("printers.add"), close => h("form", { onsubmit: action(async event => {
    const isRemoved = event.submitter?.value === "remove";
    const next = { name: name.value.trim(), address: connection.value ? local + connection.value : address.value.trim(), paper: paper.value };
    const renamed = links => isRemoved ? links.filter(l => l.printer !== printer?.name) : links.map(l => l.printer === printer?.name ? { ...l, printer: next.name } : l);
    await save(({ printers, destinations, stations }) => ({
      printers: printer ? printers.flatMap(p => p.name !== printer.name ? [p] : isRemoved ? [] : [next]) : [...printers, next],
      destinations: renamed(destinations), stations: renamed(stations),
    }));
    close();
  }, problem) }, field(t("name"), name, t("printers.name-hint")), names.length > 0 && field(t("printers.connection"), connection), addressField, field(t("printers.paper"), paper),
  h("div", { class: "actions" }, h("button", { class: "main" }, t("save")), printer && h("button", { class: "danger", value: "remove", formnovalidate: true }, t("remove")))));
}
