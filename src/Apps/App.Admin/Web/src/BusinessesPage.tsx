import { useAnswer } from "@screens/shared/useAnswer";
import { useState } from "react";
import { goTo } from "./Application";
import { ask, type Business, type Key } from "./service";
import { AddBusinessSheet, KeySheet } from "./sheets";
import { ago, explainNeed, isLate, many, stateOf } from "./words";

const filters = { all: "All", help: "Needs you", pay: "Payment due" } as const;
type Filter = keyof typeof filters;

const needsUs = (business: Business): boolean => business.needs.some(need => explainNeed(need, business).isUrgent);

const fits = (business: Business, filter: Filter): boolean => filter === "all" || (filter === "help" ? needsUs(business) : business.needs.some(need => need.code.startsWith("payment.")));

/** Finds names and phone numbers. Spaces in a number do not matter. */
function matches({ name, ownerName, phone, sites }: Business, typed: string): boolean {
  const wanted = typed.trim().toLowerCase();
  const digits = wanted.replace(/[\s-]/g, "");
  return [name, ownerName, ...sites.map(site => site.name)].some(text => text?.toLowerCase().includes(wanted)) || (/^\+?\d+$/.test(digits) && (phone ?? "").replace(/\D/g, "").includes(digits.replace("+", "")));
}

/** Late payments first, then what is broken, what is due soon, and whoever waits for a computer. */
const rank = (business: Business): number => isLate(business) ? 0 : needsUs(business) ? 1 : business.needs.length > 0 ? 2 : stateOf(business).look === "wait" ? 3 : 4;

export function BusinessesPage({ isAdmin }: { isAdmin: boolean }) {
  const [all] = useAnswer(() => ask("ListBusinesses"), 60_000);
  const [filter, setFilter] = useState<Filter>("all");
  const [typed, setTyped] = useState("");
  const [isAdding, setAdding] = useState(false);
  const [made, setMade] = useState<{ key: Key; phone: string } | null>(null);
  if (!all) return null;

  const count = all.filter(needsUs).length;
  const shown = all.filter(business => fits(business, filter) && matches(business, typed)).toSorted((a, b) => rank(a) - rank(b) || a.name.localeCompare(b.name));
  return (
    <>
      <div className="top">
        <div>
          <h1>{count === 0 ? "Nobody needs you" : `${many(count, "business", "businesses")} ${count === 1 ? "needs" : "need"} you`}</h1>
          <p>{many(all.length, "business", "businesses")}, {many(all.reduce((sum, business) => sum + business.sites.length, 0), "branch", "branches")}</p>
        </div>
        {isAdmin && <button type="button" className="main" onClick={() => setAdding(true)}>Add business</button>}
      </div>
      <div className="filter">
        {Object.entries(filters).map(([name, title]) => <button type="button" key={name} aria-pressed={name === filter} onClick={() => setFilter(name as Filter)}>{title}</button>)}
        <input type="search" aria-label="Name or phone" placeholder="Name or phone" value={typed} onChange={event => setTyped(event.target.value)} />
      </div>
      <ul className="listing">
        {shown.map(business => {
          const { words, look } = stateOf(business);
          return (
            <li key={business.businessId}>
              <a className="listed wide" href={`#/business/${business.businessId}`}>
                <span><b>{business.name}</b><small>{business.sites.map(site => site.name).join(", ")}</small></span>
                <span className={`state ${look}`}>{words}</span>
                <small>{!business.sites.some(site => site.isConnected) ? "No PC connected yet" : business.lastBackupAt ? `Backed up ${ago(business.lastBackupAt)}` : "Nothing backed up yet"}</small>
              </a>
            </li>
          );
        })}
      </ul>
      {shown.length === 0 && <p className="soft">{all.length === 0 ? "Add the first business to create its licence key." : "No business fits."}</p>}
      {isAdding && <AddBusinessSheet onClose={() => setAdding(false)} onAdded={(key, phone) => { setAdding(false); setMade({ key, phone }); }} />}
      {made && <KeySheet made={made.key} phone={made.phone} onClose={() => goTo("business", made.key.businessId)} />}
    </>
  );
}
