import { useDeferredValue, useState } from "react";
import { rupees } from "@pages/shared/amounts.js";
import { colorOf, secondNameOf } from "@pages/shared/parts.js";
import { AvailabilitySheet } from "../availability/AvailabilitySheet";
import { ask as askEngine } from "@screens/shared/engine";
import { ActionButton } from "@screens/shared/Form";
import { Icon } from "@screens/shared/Icon";
import { useChanges } from "@screens/shared/changes";
import { useAnswer } from "@screens/shared/useAnswer";
import { isShown, isSoldOut } from "../../Pages/data.js";
import { ask, type Item, t } from "../connection";
import { exportMenu } from "./file";
import { ItemSheet } from "./ItemSheet";
import { categories, findGone, items, matches, paisaOf, seesAvailability, seesCosts } from "./state";

export interface PartProps { readAgain: () => Promise<void>; onImport: () => void }

export function ItemsPart({ readAgain, onImport }: PartProps) {
  const [text, setText] = useState("");
  const [groupId, setGroupId] = useState("");
  const [open, setOpen] = useState<Item | "new" | null>(null);
  const [switched, setSwitched] = useState<string | null>(null);
  const isFound = matches(useDeferredValue(text));
  const [catalog, readCatalog] = useAnswer(() => askEngine("ReadCatalog"), undefined, { isQuiet: true });
  const [costs, readCosts] = useAnswer(async () => seesCosts() ? ask("restaurant.ReadCosts") : []);
  useChanges(type => {
    if (type === null || type.startsWith("item.picture")) readCatalog().catch(() => {});
    if (type === null || type === "restaurant.save-costs") return readCosts();
  });
  const pictures = new Map(catalog?.entries.map(entry => [entry.itemId, entry.pictureKey]));
  const costOf = new Map(costs?.flatMap(({ sizeId, cost }) => cost === null ? [] : [[sizeId, cost] as const]));

  // As on the menu: by category, and inside of it by place.
  const shown = categories().filter(c => !groupId || c.groupId === groupId).flatMap(category => items().filter(item => item.groupId === category.groupId && isFound(item)).map(item => ({ item, category })));
  return (
    <>
      <div className="filters">
        <input type="search" value={text} onChange={event => setText(event.target.value)} placeholder={t("find-dish")} aria-label={t("find-dish")} autoComplete="off" dir="auto" />
        <select aria-label={t("part")} value={groupId} onChange={event => setGroupId(event.target.value)}>
          <option value="">{t("menu.all-categories")}</option>
          {categories().map(c => <option key={c.groupId} value={c.groupId}>{c.name}</option>)}
        </select>
        <button type="button" onClick={onImport}>{t("menu.import")}</button>
        <ActionButton run={exportMenu}>{t("reports.export")}</ActionButton>
        {categories().length > 0 && <button type="button" className="main" onClick={() => setOpen("new")}>{t("new-dish")}</button>}
      </div>
      {shown.length === 0 ? <p className="empty">{items().length === 0 ? t("empty-menu") : t("no-dish-found")}</p> : (
        <div className="report customers menu-table">
          <table>
            <thead>
              <tr>
                <th scope="col">{t("menu.item")}</th><th scope="col">{t("part")}</th><th scope="col" className="number">{t("price")}</th>
                {seesCosts() && <th scope="col" className="number">{t("cost")}</th>}{seesAvailability() && <th scope="col">{t("menu.availability")}</th>}
              </tr>
            </thead>
            <tbody>
              {shown.map(({ item, category }) => (
                <tr key={item.itemId} className={isShown(item) ? undefined : "off"}>
                  <th scope="row">
                    <button type="button" className="link with-picture" onClick={() => setOpen(item)}>
                      <span className="thumbnail">{pictures.get(item.itemId) ? <img src={`/v1/pictures/${pictures.get(item.itemId)}`} alt="" loading="lazy" /> : <Icon name="menu" />}</span>
                      <span><bdi>{item.name}</bdi>{secondNameOf(item) && <small lang="ur" dir="auto">{secondNameOf(item)}</small>}</span>
                    </button>
                    {!item.isActive && <span className="badge">{t("hidden")}</span>}
                  </th>
                  <td data-title="">{category.color && <span className={`swatch${colorOf(category.color)}`} />} {category.name}</td>
                  <td className="number amounts">{item.sizes.map(size => <span key={size.sizeId}>{size.name && <small>{size.name}</small>} {rupees(paisaOf(size.price))}</span>)}</td>
                  {seesCosts() && (
                    <td className="number amounts" data-title={t("cost")}>
                      {item.sizes.map(({ sizeId }) => { const cost = costOf.get(sizeId); return <span key={sizeId}>{cost === undefined ? <small>{t("menu.no-cost")}</small> : rupees(paisaOf(cost))}</span>; })}
                    </td>
                  )}
                  {seesAvailability() && <td>{isShown(item) && <button type="button" className={goneText(item) ? "danger" : "quiet"} aria-label={`${item.name}: ${goneText(item) ?? t("menu.available")}`} onClick={() => setSwitched(item.itemId)}>{goneText(item) ?? t("menu.available")}</button>}</td>}
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
      {open && <ItemSheet item={open === "new" ? null : open} groupId={groupId || null} costs={costOf} onClose={() => setOpen(null)} onSaved={async () => { await Promise.all([readAgain(), readCatalog(), readCosts()]); }} />}
      {switched && <AvailabilitySheet itemId={switched} onClose={() => setSwitched(null)} />}
    </>
  );
}

/** Null as long as all of it can be ordered. */
function goneText(item: Item): string | null {
  const gone = findGone(item);
  if (gone) return t(gone.until ? "menu.unavailable-today" : "sold-out");
  const sizes = item.sizes.filter(size => isSoldOut(item, size));
  return sizes.length > 0 ? t("menu.unavailable-sizes", { names: sizes.map(size => size.name).join(", ") }) : null;
}
