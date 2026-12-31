// What to do with each item, by what it earns and how often it is sold.

import { count, rupees } from "../../../Pages/shared/amounts.js";
import { goTo, mayOpen } from "../../../Pages/shared/applications.js";
import { isolate } from "../../../Pages/shared/findings.js";
import type { Guide } from "../reports";
import { t } from "../shared/words";
import type { List } from "./insights";
import { addressOf } from "./ReportsPage";
import { columnNamed, sumOf, type Table } from "./table";

// The engine finds a low margin from the same limit.
const LowMarginFrom = 50;

// Bread and drinks sell so often that an average would call everything else rare. The item in the middle does not move with them.
const FewBelow = .5;
const MostShown = 3;

const groups = ["promote", "keep", "remove", "price"] as const;
type Group = typeof groups[number];

interface Item { name: string; sold: number; profit: number; cost: number }

interface ItemGroupsProps { table: Table; report: NonNullable<Guide["profitReport"]>; list: List }

export function ItemGroups({ table, report, list }: ItemGroupsProps) {
  const { items, withoutCost } = divide(table, list, report.unsold);
  const enter = mayOpen(report.page) && <button type="button" onClick={() => goTo(report.page)}>{t("findings.enter-costs")}</button>;
  const address = addressOf(report.name, list.from, list.to);
  const isEmpty = table.rows.length === withoutCost;
  return (
    <section className="insight">
      <h2>{t("findings.groups")} {!isEmpty && <a href={address}>{t("dashboard.report")}</a>}</h2>
      {isEmpty ? <div className="no-costs"><p>{t("findings.no-costs")}</p>{enter}</div> : (
        <>
          <p className="hint">{t("findings.groups.detail", { percent: isolate(`${LowMarginFrom}%`) })}</p>
          <div className="item-groups">
            {groups.map(group => (
              <div key={group} className={`group-${group}`}>
                <h3>{t(`findings.group.${group}`)}</h3>
                <small>{t(`findings.group.${group}.detail`)}</small>
                <ul>{items[group].slice(0, MostShown).map(item => <Line key={item.name} item={item} />)}</ul>
                {items[group].length === 0 && <p>{t("findings.group.none")}</p>}
                {items[group].length > MostShown && <a className="plain-link" href={address}>{t("findings.group.more", { count: items[group].length - MostShown })}</a>}
              </div>
            ))}
          </div>
          {withoutCost > 0 && <div className="no-costs"><p>{t("findings.without-cost", { count: withoutCost })}</p>{enter}</div>}
        </>
      )}
    </section>
  );
}

const Line = ({ item: { name, sold, profit } }: { item: Item }) => (
  <li><b><bdi>{name}</bdi></b><span>{t("findings.sold", { count: count(sold) })}</span>{sold > 0 && <Each amount={Math.round(profit / sold / 100) * 100} />}</li>
);

const Each = ({ amount }: { amount: number }) =>
  amount < 0 ? <span className="down">{t("findings.each-lost", { amount: isolate(rupees(-amount)) })}</span> : <span>{t("findings.each", { amount: isolate(rupees(amount)) })}</span>;

function divide(table: Table, list: List, unsold: string): { items: Record<Group, Item[]>; withoutCost: number } {
  const [name, quantity, percent, profit] = ["Item", "Quantity", "CostPercent", "Profit"].map(column => columnNamed(table, column));
  const soldOf = (row: Table["rows"][number]) => sumOf([row], quantity!) / 1000;
  const all = table.rows.map(soldOf).sort((a, b) => a - b);
  const middle = all[all.length >> 1] ?? 0;
  const items: Record<Group, Item[]> = { promote: [], keep: [], remove: [], price: [] };
  let withoutCost = 0;
  for (const row of table.rows) {
    if ((row[profit!.place] ?? null) === null) { withoutCost++; continue; }

    // What was given away for nothing has a cost, but no share of a price.
    const cost = Number(row[percent!.place] ?? 100);
    const item = { name: String(row[name!.place]), sold: soldOf(row), profit: sumOf([row], profit!), cost };
    const [isLow, isMany] = [cost >= LowMarginFrom, item.sold >= FewBelow * middle];
    items[isLow ? isMany ? "price" : "remove" : isMany ? "keep" : "promote"].push(item);
  }

  // The first ones are where most can be won.
  const each = ({ profit, sold }: Item) => profit / sold;
  items.promote.sort((a, b) => each(b) - each(a));
  items.keep.sort((a, b) => b.profit - a.profit);
  items.price.sort((a, b) => b.cost - a.cost);
  items.remove.sort((a, b) => a.sold - b.sold);

  // The report has no line for what nobody bought.
  items.remove.unshift(...list.findings.filter(f => f.name === unsold && Number(f.value) === 0).map(f => ({ name: f.subject ?? "", sold: 0, profit: 0, cost: 0 })));
  return { items, withoutCost };
}
