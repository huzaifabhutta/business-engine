import { useState } from "react";
import { rupees, toPaisa } from "@pages/shared/amounts.js";
import { ActionButton } from "@screens/shared/Form";
import { say } from "@screens/shared/messages";
import { Sheet } from "@screens/shared/Sheet";
import { useAnswer } from "@screens/shared/useAnswer";
import { ask, type RoomWord, send, type StartingMenu, t } from "../connection";
import type { PartProps } from "./ItemsPart";

/** Instead of an empty page: three usual menus to begin with. */
export function StartingMenus({ readAgain, onImport }: PartProps) {
  const [menus] = useAnswer(() => ask("restaurant.ListStartingMenus"));
  const [open, setOpen] = useState<StartingMenu | null>(null);
  return (
    <>
      <p>{t("starting.explain")}</p>
      <div className="starting-menus">
        {menus?.map(menu => (
          <button key={menu.name} type="button" onClick={() => setOpen(menu)}>
            <strong>{nameOf(menu)}</strong><span>{[...new Set(menu.rows.map(row => row.category))].join(", ")}</span><small>{t("starting.count", { count: new Set(menu.rows.map(row => row.name)).size })}</small>
          </button>
        ))}
      </div>
      <h2>{t("starting.own")}</h2>
      <div className="actions">
        <button type="button" onClick={onImport}>{t("menu.import")}</button><button type="button" onClick={() => { location.hash = "#/menu/categories"; }}>{t("starting.by-hand")}</button>
      </div>
      {open && (
        <Sheet title={nameOf(open)} isWide onClose={() => setOpen(null)}>
          <p className="warning">{t("starting.prices")}</p>
          <div className="report">
            <table>
              <thead><tr><th scope="col">{t("part")}</th><th scope="col">{t("menu.item")}</th><th scope="col">{t("size")}</th><th scope="col" className="number">{t("price")}</th></tr></thead>
              <tbody>{open.rows.map(row => <tr key={row.number}><td>{row.category}</td><td><strong>{row.name}</strong></td><td>{row.size}</td><td className="number">{rupees(toPaisa(row.price ?? "0") ?? 0)}</td></tr>)}</tbody>
            </table>
          </div>
          <ActionButton className="main" run={async () => {
            await send("restaurant.ImportMenu", { rows: open.rows });
            await readAgain();
            say(t("saved"));
          }}>{t("starting.use")}</ActionButton>
        </Sheet>
      )}
    </>
  );
}

const nameOf = (menu: StartingMenu): string => t(`starting.${menu.name}` as RoomWord);
