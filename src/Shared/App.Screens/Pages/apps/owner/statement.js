// Brings in the file of a bank or wallet. A person sees how it was understood before anything is saved.

import * as api from "../../shared/api.js";
import { rupees, toPaisa } from "../../shared/amounts.js";
import { action, field, h, openSheet, say, show } from "../../shared/dom.js";
import { dayText } from "../../shared/parts.js";
import { explain, t } from "../../shared/words.js";

const problem = error => say(explain(error), "bad");
const largest = 5_000_000;

export function openImport(method, whenDone) {
  const place = h("div", { class: "fields" });
  const input = h("input", { type: "file", accept: ".csv,.txt,text/csv,text/plain" });
  let asked = 0;
  openSheet(t("money.import"), close => {
    input.addEventListener("change", () => take().catch(problem));
    return [h("p", { class: "hint" }, t("money.import-hint")), field(t("money.file"), input), place];

    async function take() {
      show(place);
      const [file] = input.files;
      if (!file) return;
      if (file.size > largest) return say(t("refused:statement.too-long"), "bad");
      const bytes = new Uint8Array(await file.arrayBuffer());
      if (isSpreadsheet(bytes)) return say(t("money.excel"), "bad");
      await look(readText(bytes), null);
    }

    async function look(text, layout) {
      // While one answer is on its way, the person may choose another column. Only the last answer counts.
      const mine = ++asked;
      const preview = await api.ask("ReadStatement", { method, text, layout });
      if (mine === asked) draw(text, preview);
    }

    function draw(text, preview) {
      const layout = preview.layout;
      const added = preview.count - preview.known;
      const change = part => look(text, { ...layout, ...part }).catch(problem);
      const column = (name, words, isOptional) => {
        const select = h("select", { onchange: () => change({ [name]: select.value === "" ? null : Number(select.value) }) },
          (isOptional || layout[name] === null) && h("option", { value: "", selected: layout[name] === null }, t(isOptional ? "money.no-column" : "money.choose-column")),
          preview.headings.map((heading, i) => h("option", { value: i, selected: layout[name] === i }, heading.trim() || t("money.column", { number: i + 1 }))));
        return field(t(words), select);
      };
      const order = h("select", { onchange: () => change({ dateOrder: order.value }) },
        ["DayFirst", "MonthFirst"].map(o => h("option", { value: o, selected: layout.dateOrder === o }, t(`money:${o}`))));
      show(place,
        column("dateColumn", "money.date-column"), field(t("money.date-order"), order), column("amountColumn", "money.amount-column"), column("referenceColumn", "money.reference-column", true),
        preview.first.length > 0 && h("div", { class: "report" }, h("table", {},
          h("thead", {}, h("tr", {}, h("th", {}, t("money.date")), h("th", { class: "number" }, t("column.Amount")), h("th", {}, t("column.Reference")))),
          h("tbody", {}, preview.first.map(line => h("tr", {}, h("td", {}, h("bdi", {}, dayText(line.date))), h("td", { class: "number" }, rupees(toPaisa(line.amount))), h("td", {}, h("bdi", {}, line.reference ?? "–"))))))),
        h("ul", { class: "plain" },
          h("li", {}, h("strong", {}, t("money.found", { count: preview.count, amount: rupees(toPaisa(preview.total)) }))),
          preview.known > 0 && h("li", {}, t("money.known", { count: preview.known })),
          preview.withoutAmount > 0 && h("li", {}, t("money.without-amount", { count: preview.withoutAmount })),
          preview.problemCount > 0 && h("li", { class: "warning" }, t("money.left-out", { count: preview.problemCount }),
            h("ul", { class: "plain" }, preview.problems.map(p => h("li", {}, t(`money:${p.problem}`, { line: p.number })))))),
        h("button", { type: "button", class: "main", disabled: added === 0, onclick: action(async () => {
          const result = await api.send("ImportSettlements", { method, text, layout });
          close();
          say(t("money.imported", { count: result.added }));
          await whenDone();
        }, problem) }, t("money.bring-in", { count: added })));
    }
  });
}

// An Excel file is a packed folder, or begins with the sign of the old format.
const isSpreadsheet = bytes => (bytes[0] === 0x50 && bytes[1] === 0x4b) || (bytes[0] === 0xd0 && bytes[1] === 0xcf);

function readText(bytes) {
  if (bytes[0] === 0xff && bytes[1] === 0xfe) return new TextDecoder("utf-16le").decode(bytes);
  if (bytes[0] === 0xfe && bytes[1] === 0xff) return new TextDecoder("utf-16be").decode(bytes);
  try { return new TextDecoder("utf-8", { fatal: true }).decode(bytes); } catch { return new TextDecoder("windows-1252").decode(bytes); }
}
