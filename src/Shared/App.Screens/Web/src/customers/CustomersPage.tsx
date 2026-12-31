import { useDeferredValue, useState } from "react";
import { rupees } from "../../../Pages/shared/amounts.js";
import { download, titleOf } from "../reports/export";
import { type Answer, ask, onSite, type Site } from "../shared/engine";
import { ActionButton } from "../shared/Form";
import { useChanges } from "../shared/changes";
import { dateAndTime } from "../shared/text";
import { useAnswer } from "../shared/useAnswer";
import { t } from "../shared/words";
import { canManage, type Customer, hasCredit, paisaOf } from "./account";
import { CustomerSheet } from "./CustomerSheet";

type Part = Answer<"ListCustomers">;

const Shortest = 3;
const MostExported = 20_000;
const open = (contactId: string) => { location.hash = `#/customers/${contactId}`; };

export function CustomersPage({ site }: { site: Site }) {
  const [text, setText] = useState("");
  const [isOwing, setOwing] = useState(false);
  const [isAdding, setAdding] = useState(false);
  const wanted = useDeferredValue(text.trim());
  const canOwe = hasCredit(site);
  return (
    <>
      <h1>{t("customers")}</h1>
      <div className="filters">
        <input type="search" value={text} onChange={event => setText(event.target.value)} placeholder={t("customers.find")} aria-label={t("customers.find")} autoComplete="off" dir="auto" />
        {canManage() && canOwe && (
          <div className="groups">
            {[false, true].map(only => <button key={String(only)} type="button" aria-pressed={isOwing === only} onClick={() => setOwing(only)}>{t(only ? "customers.owing" : "customers.all")}</button>)}
          </div>
        )}
        {onSite() && <button type="button" className="main" onClick={() => setAdding(true)}>{t("customers.add")}</button>}
      </div>
      {canManage() ? <Everyone text={wanted} isOwing={isOwing} canOwe={canOwe} /> : <Found text={wanted} />}
      {isAdding && <CustomerSheet site={site} onClose={() => setAdding(false)} onSaved={open} />}
    </>
  );
}

/** At the counter, nobody reads through all customers. They look for the one who is there. */
function Found({ text }: { text: string }) {
  const [found] = useAnswer(async () => text.length < Shortest ? [] : ask("FindContacts", { text }), undefined, { about: text });
  if (text.length < Shortest) return <p className="empty">{t("customers.find-hint")}</p>;
  if (!found) return null;
  if (found.length === 0) return <p className="empty">{t("customers.not-found")}</p>;
  return (
    <div className="rows">
      {found.map(({ contactId, name, phone }) => (
        <button key={contactId} type="button" className="row" onClick={() => open(contactId)}><strong><bdi>{name}</bdi></strong>{phone && <bdi dir="ltr">{phone}</bdi>}</button>
      ))}
    </div>
  );
}

function Everyone({ text, isOwing, canOwe }: { text: string; isOwing: boolean; canOwe: boolean }) {
  const read = (after: string | null): Promise<Part> => ask("ListCustomers", { text, isOwing, after });
  const about = `${isOwing} ${text}`;
  const [first, readAgain] = useAnswer(() => read(null), undefined, { about });

  // Further parts belong to what was asked then.
  const [later, setLater] = useState<{ about: string; parts: Part[] }>({ about, parts: [] });
  const more = later.about === about ? later.parts : [];
  useChanges(change => more.length === 0 && (change === null || /^(contact|customer|sale|invoice)\./.test(change)) ? readAgain() : null);
  if (!first) return null;
  const parts = [first, ...more];
  const next = parts.at(-1)?.next ?? null;
  const customers = parts.flatMap(part => part.customers);
  if (customers.length === 0) return <p className="empty">{t(text || isOwing ? "customers.not-found" : "customers.none")}</p>;
  const save = async () => {
    const all: Customer[] = [];
    for (let after: string | null = null, isFirst = true; (isFirst || after !== null) && all.length < MostExported; isFirst = false) {
      const part: Part = await read(after);
      all.push(...part.customers);
      after = part.next;
    }

    const today = new Date().toISOString().slice(0, 10);
    download(today, today, {
      title: titleOf(t("customers")), isRightToLeft: document.dir === "rtl",
      columns: [
        { title: t("name"), kind: "Text" }, { title: t("customers.phone"), kind: "Text" }, { title: t("customers.orders"), kind: "Quantity" }, { title: t("column.Net"), kind: "Money" },
        { title: t("customers.balance"), kind: "Money" }, { title: t("customers.limit"), kind: "Money" }, { title: t("customers.last"), kind: "Text" },
      ],
      rows: all.map(c => [c.name, c.phone, c.saleCount, Number(c.net), Number(c.balance), c.creditLimit === null ? null : Number(c.creditLimit), c.lastSaleAt ? dateAndTime(c.lastSaleAt) : null]),
      sums: null,
    });
  };
  return (
    <>
      <div className="actions">
        {canOwe && <p className="total-owed"><span>{t("customers.total-owed")}</span> <strong>{rupees(paisaOf(first.totalOwed))}</strong></p>}
        <ActionButton run={save}>{t("reports.export")}</ActionButton>
      </div>
      <div className="report customers">
        <table>
          <thead>
            <tr>
              <th scope="col">{t("name")}</th><th scope="col">{t("customers.phone")}</th><th scope="col" className="number">{t("customers.orders")}</th>
              <th scope="col" className="number">{t("column.Net")}</th>{canOwe && <th scope="col" className="number">{t("customers.balance")}</th>}<th scope="col">{t("customers.last")}</th>
            </tr>
          </thead>
          <tbody>
            {customers.map(c => (
              <tr key={c.contactId}>
                <th scope="row"><button type="button" className="link" onClick={() => open(c.contactId)}><bdi>{c.name}</bdi></button></th>
                <td><bdi dir="ltr">{c.phone}</bdi></td><td className="number" data-title={t("customers.orders")}>{c.saleCount}</td><td className="number" data-title={t("column.Net")}>{rupees(paisaOf(c.net))}</td>
                {canOwe && <td className={paisaOf(c.balance) > 0 ? "number owed" : "number"} data-title={t("customers.balance")}>{rupees(paisaOf(c.balance))}</td>}
                <td data-title={c.lastSaleAt ? t("customers.last") : undefined}>{c.lastSaleAt && <bdi>{dateAndTime(c.lastSaleAt)}</bdi>}</td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
      {next !== null && <ActionButton run={async () => { const part = await read(next); setLater({ about, parts: [...more, part] }); }}>{t("customers.more")}</ActionButton>}
    </>
  );
}
