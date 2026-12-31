// What somebody can do something about.

import { rupees, toPaisa } from "../../../Pages/shared/amounts.js";
import { goTo, mayOpen } from "../../../Pages/shared/applications.js";
import type { Guide } from "../reports";
import { useChanges } from "../shared/changes";
import { ask, onSite, type Site } from "../shared/engine";
import { dayText } from "../shared/text";
import { useAnswer } from "../shared/useAnswer";
import { t } from "../shared/words";
import type { Entry } from "./entry";

const EveryHalfMinute = 30_000;

// An invoice is usually paid while the customer is still there.
const LongUnpaid = 30;

interface AttentionProps {
  site: Site;
  guide: Guide;

  /** The day beside it, if there is one. */
  date?: string;

  /** What comes from somewhere else, after what goes on here. */
  more?: () => Promise<Entry[]>;
}

export function Attention({ site, guide, date, more }: AttentionProps) {
  const [entries, readAgain] = useAnswer(async () => (await Promise.all([findEntries(site, guide), more?.() ?? []])).flat(), EveryHalfMinute, { isQuiet: true });
  useChanges(readAgain);
  if (!entries) return <section className="panel"><h2>{t("attention")}</h2></section>;
  return (
    <section className="panel attention" data-day={date}>
      <h2>{t("attention")}</h2>
      {entries.length === 0 && <p className="empty">{t("attention.none")}</p>}
      <ul>
        {entries.map(({ key, title, detail, action, run }) => (
          <li key={key}><div><strong>{title}</strong>{detail && <small>{detail}</small>}</div>{run && <button type="button" onClick={run}>{action}</button>}</li>
        ))}
      </ul>
    </section>
  );
}

const minutesSince = (time: string) => Math.floor((Date.now() - new Date(time).getTime()) / 60_000);

async function findEntries(site: Site, guide: Guide): Promise<Entry[]> {
  const [now, open, tax, devices] = await Promise.all([ask("ReadDashboard", { date: null }), ask("ReadOpenDay"), ask("ReadTaxBacklog"), onSite() ? ask("ListDevices") : [], guide.live?.read()]);
  const found: Entry[] = [];

  // Money comes first. Only a device with a drawer can close a day or take it.
  if (now.until === null && site.isStation)
    found.push({ key: "day", title: t("attention.day", { day: dayText(open.businessDate) }), detail: t("attention.day.detail"), action: t("attention.day.do"), run: () => goTo("cash") });
  for (const invoice of open.dueInvoices ?? []) {
    const { orderId } = invoice;
    if (!orderId || !site.isStation || minutesSince(invoice.issuedAt) < LongUnpaid) continue;
    found.push({
      key: invoice.saleId, title: t("attention.unpaid", { number: invoice.invoiceNumber, minutes: minutesSince(invoice.issuedAt) }),
      detail: [rupees(toPaisa(invoice.amount) ?? 0), ...invoice.notes.map(note => note.value)].join(" · "), action: t("attention.unpaid.do"), run: () => goTo("pay", orderId),
    });
  }

  found.push(...guide.live?.attention() ?? []);
  const refused = (tax.invoices ?? []).filter(i => i.status !== "Pending").length;
  if (refused > 0) found.push({ key: "tax", title: t("attention.tax", { count: refused }), ...(mayOpen("tax") ? { action: t("attention.review"), run: () => goTo("tax") } : {}) });
  for (const device of devices.filter(d => d.state === "Waiting"))
    found.push({ key: device.deviceId, title: t("attention.device", { name: device.name }), action: t("attention.review"), run: () => goTo("settings") });
  return found;
}
