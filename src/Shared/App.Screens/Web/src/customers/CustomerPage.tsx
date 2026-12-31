import { useState } from "react";
import { rupees } from "../../../Pages/shared/amounts.js";
import { ask, may, onSite, type Site } from "../shared/engine";
import { ActionButton } from "../shared/Form";
import { useChanges } from "../shared/changes";
import { dateAndTime } from "../shared/text";
import { useAnswer } from "../shared/useAnswer";
import { t } from "../shared/words";
import { type Account, hasCredit, paisaOf } from "./account";
import { showReceipt } from "../till/receipt";
import { CustomerSheet } from "./CustomerSheet";
import { PaymentSheet } from "./PaymentSheet";

type Entry = Account["entries"][number];

export function CustomerPage({ site, contactId, canReprint }: { site: Site; contactId: string; canReprint: boolean }) {
  const read = (after: string | null): Promise<Account> => ask("ReadCustomer", { contactId, after });
  const [account, readAgain] = useAnswer(() => read(null));
  const [older, setOlder] = useState<Account[]>([]);
  const [sheet, setSheet] = useState<"edit" | "payment" | null>(null);
  useChanges(change => older.length === 0 && (change === null || /^(contact|customer|sale|invoice)\./.test(change)) ? readAgain() : null);
  if (!account) return null;
  const { customer } = account;
  const parts = [account, ...older];
  const next = parts.at(-1)?.next ?? null;
  const entries = parts.flatMap(part => part.entries);
  const canOwe = hasCredit(site);
  const balance = paisaOf(customer.balance);
  const canTake = Boolean(site.isStation) && may("sales.sell");
  const close = () => setSheet(null);
  return (
    <>
      <div className="page-head">
        <a className="back" href="#/customers">{t("customers.back")}</a>
        <h1><bdi>{customer.name}</bdi></h1>
        {customer.phone && <p><bdi dir="ltr">{customer.phone}</bdi></p>}
      </div>
      <dl className="figures">
        {canOwe && <div><dt>{t(balance < 0 ? "customers.in-credit" : "customers.balance")}</dt><dd className={balance > 0 ? "owed" : undefined}>{rupees(Math.abs(balance))}</dd></div>}
        {canOwe && <div><dt>{t("customers.limit")}</dt><dd>{customer.creditLimit === null ? "–" : rupees(paisaOf(customer.creditLimit))}</dd></div>}
        <div><dt>{t("customers.orders")}</dt><dd>{customer.saleCount}</dd></div>
        <div><dt>{t("column.Net")}</dt><dd>{rupees(paisaOf(customer.net))}</dd></div>
        <div><dt>{t("customers.average")}</dt><dd>{customer.saleCount > 0 ? rupees(Math.round(paisaOf(customer.net) / customer.saleCount / 100) * 100) : "–"}</dd></div>
      </dl>
      <div className="actions">
        {canOwe && canTake && <button type="button" className="main" onClick={() => setSheet("payment")}>{t("customers.pay")}</button>}
        {onSite() && may("orders.take") && <button type="button" onClick={() => setSheet("edit")}>{t("edit")}</button>}
      </div>
      {canOwe && !canTake && onSite() && <p className="hint">{t("pay.not-here")}</p>}
      {entries.length === 0 ? <p className="empty">{t("customers.no-entries")}</p> : (
        <div className="report account">
          <table>
            <thead>
              <tr>
                <th scope="col">{t("activity.time")}</th><th scope="col">{t("customers.entry")}</th><th scope="col" className="number">{t("customers.amount")}</th>
                {canOwe && <><th scope="col" className="number">{t("customers.on-account")}</th><th scope="col" className="number">{t("customers.balance")}</th></>}<th scope="col" />
              </tr>
            </thead>
            <tbody>{entries.map(entry => <Row key={entry.entryId} entry={entry} contactId={contactId} canOwe={canOwe} canReprint={canReprint} />)}</tbody>
          </table>
        </div>
      )}
      {next !== null && <ActionButton run={async () => { const part = await read(next); setOlder(parts => [...parts, part]); }}>{t("activity.older")}</ActionButton>}
      {sheet === "edit" && <CustomerSheet site={site} customer={customer} onClose={close} onSaved={readAgain} />}
      {sheet === "payment" && <PaymentSheet customer={customer} onClose={close} />}
    </>
  );
}

function Row({ entry, contactId, canOwe, canReprint }: { entry: Entry; contactId: string; canOwe: boolean; canReprint: boolean }) {
  const { entryId, kind, invoiceNumber, method, reference, amount, change, balance } = entry;
  const print = () => {
    if (kind === "Payment") location.hash = `#/customers/${contactId}/payment/${entryId}`;
    else showReceipt(entryId, { home: `customers/${contactId}`, isAgain: true });
  };
  return (
    <tr>
      <td><bdi>{dateAndTime(entry.at)}</bdi></td>
      <th scope="row">{t(`customers.${kind}`)} <bdi>{invoiceNumber ?? [method && t(`method.${method}`), reference].filter(Boolean).join(" · ")}</bdi></th>
      <td className="number" data-title={t("customers.amount")}>{rupees(paisaOf(amount))}</td>
      {canOwe && <><td className="number" data-title={t("customers.on-account")}>{paisaOf(change) === 0 ? "–" : rupees(paisaOf(change))}</td><td className="number" data-title={t("customers.balance")}>{rupees(paisaOf(balance))}</td></>}
      <td>{(kind === "Payment" ? onSite() : canReprint) && (may("receipts.old") || isToday(entry.at)) && <button type="button" onClick={print}>{t(kind === "Payment" ? "customers.slip" : "bills.receipt-again")}</button>}</td>
    </tr>
  );
}

// The engine decides. This only keeps a button away that would usually be refused.
const isToday = (at: string): boolean => Date.now() - Date.parse(at) < 86_400_000;
