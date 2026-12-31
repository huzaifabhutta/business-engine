import { useReducer, useState } from "react";
import { ActionButton } from "@screens/shared/Form";
import { useChanges } from "@screens/shared/changes";
import { send } from "@screens/shared/engine";
import { Sheet } from "@screens/shared/Sheet";
import { data, isShown, isSoldOut, readSoldOut } from "../../Pages/data.js";
import { type Item, type Size, t } from "../connection";
import { findGone } from "../menu/state";

const isGone = (item: Item) => item.sizes.some(size => isSoldOut(item, size));

/** What is gone comes first, because that is what somebody wants to bring back. */
function find(text: string): Item[] {
  const words = text.toLowerCase().split(/\s+/).filter(word => word);
  return (data.dishes as Item[]).filter(item => isShown(item) && words.every(word => `${item.code} ${item.name}`.toLowerCase().includes(word))).sort((a, b) => Number(isGone(b)) - Number(isGone(a)));
}

/** Whoever cooks notices it first, so everybody may switch it. With an item, it is only about that one. */
export function AvailabilitySheet({ itemId, onClose }: { itemId?: string; onClose: () => void }) {
  const [, draw] = useReducer((count: number) => count + 1, 0);

  // Only a search brings another order. If a row moved away when it is switched, the next tap would hit another one.
  const [found, setFound] = useState(() => find("").filter(item => itemId === undefined || item.itemId === itemId));
  useChanges(type => { if (type === null || type === "item.availability") draw(); });
  return (
    <Sheet title={t("availability")} isWide onClose={onClose}>
      <p className="hint">{t("sold-out.explain")}</p>
      {itemId === undefined && <input type="search" placeholder={t("find-dish")} aria-label={t("find-dish")} autoComplete="off" onChange={event => setFound(find(event.target.value))} />}
      <div className="rows">
        {found.length === 0 && <p className="empty">{t("nothing-found")}</p>}
        {found.flatMap(item => [
          <Switch key={item.itemId} item={item} name={item.name} whenDone={draw} />,

          // While all of it is gone, single sizes make no difference.
          ...item.sizes.length > 1 && !findGone(item) ? item.sizes.map(size => <Switch key={size.sizeId} item={item} size={size} name={`${item.name}, ${size.name}`} whenDone={draw} />) : [],
        ])}
      </div>
    </Sheet>
  );
}

function Switch({ item, size, name, whenDone }: { item: Item; size?: Size; name: string; whenDone: () => void }) {
  const gone = findGone(item, size);
  const change = (availability: "Available" | "SoldOutToday" | "SoldOut") => async () => {
    await send("ChangeAvailability", { itemId: item.itemId, variantId: size?.sizeId ?? null, availability });
    await readSoldOut();
    whenDone();
  };
  return (
    <div className="row switch" data-dish={name}>
      <div><strong>{name}</strong>{gone && <small>{t(gone.until ? "sold-out.today" : "sold-out.until-back")}</small>}</div>
      {gone ? <ActionButton className="main" run={change("Available")}>{t("sold-out.back")}</ActionButton> : (
        <div className="pair">
          <ActionButton run={change("SoldOutToday")}>{t("sold-out.today")}</ActionButton>
          <ActionButton run={change("SoldOut")}>{t("sold-out.until-back")}</ActionButton>
        </div>
      )}
    </div>
  );
}
