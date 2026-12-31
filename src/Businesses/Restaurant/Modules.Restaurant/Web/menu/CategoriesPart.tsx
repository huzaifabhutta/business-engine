import { useState } from "react";
import { colorOf } from "@pages/shared/parts.js";
import { newId } from "@screens/shared/engine";
import { Check, Choice, Field, Form, SendButton } from "@screens/shared/Form";
import { say } from "@screens/shared/messages";
import { Sheet } from "@screens/shared/Sheet";
import { data } from "../../Pages/data.js";
import { type Category, type RoomWord, send, t } from "../connection";
import type { PartProps } from "./ItemsPart";
import { categories, items, nextPosition, stationOf } from "./state";

const Colors = ["Red", "Gray", "Yellow", "Green", "Teal", "Pink"] as const;

export function CategoriesPart({ readAgain }: PartProps) {
  const [open, setOpen] = useState<Category | "new" | null>(null);
  const hasStations = data.places.length > 0;
  return (
    <>
      <div className="filters"><button type="button" className="main" onClick={() => setOpen("new")}>{t("new-group")}</button></div>
      {categories().length === 0 ? <p className="empty">{t("menu.no-categories")}</p> : (
        <div className="report customers menu-table">
          <table>
            <thead><tr><th scope="col">{t("part")}</th><th scope="col">{t("second-name")}</th><th scope="col" className="number">{t("menu.items")}</th>{hasStations && <th scope="col">{t("menu.station")}</th>}</tr></thead>
            <tbody>
              {categories().map(c => (
                <tr key={c.groupId} className={c.isActive ? undefined : "off"}>
                  <th scope="row">
                    <button type="button" className="link" onClick={() => setOpen(c)}>{c.color && <span className={`swatch${colorOf(c.color)}`} />} {c.name}</button>{!c.isActive && <span className="badge">{t("hidden")}</span>}
                  </th>
                  <td>{c.secondName && <bdi lang="ur">{c.secondName}</bdi>}</td>
                  <td className="number" data-title={t("menu.items")}>{items().filter(i => i.groupId === c.groupId).length}</td>
                  {hasStations && <td>{stationOf(c)?.name ?? (c.isActive && <span className="badge">{t("no-place")}</span>)}</td>}
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
      {open && <CategorySheet category={open === "new" ? null : open} onClose={() => setOpen(null)} onSaved={readAgain} />}
    </>
  );
}

function CategorySheet({ category, onClose, onSaved }: { category: Category | null; onClose: () => void; onSaved: () => Promise<void> }) {
  const [groupId] = useState(() => category?.groupId ?? newId());
  return (
    <Sheet title={category?.name ?? t("new-group")} onClose={onClose}>
      <Form onSend={async values => {
        const color = Colors.find(one => one === values.text("color")) ?? null;
        await send("restaurant.SaveMenuGroup", { group: {
          groupId, name: values.text("name"), position: category?.position ?? nextPosition(categories()), isActive: values.isOn("active"), secondName: values.text("second-name") || null, color,
        } });
        await onSaved();
        onClose();
        say(t("saved"));
      }}>
        <Field label={t("name")}><input name="name" required maxLength={60} defaultValue={category?.name} autoComplete="off" /></Field>
        <Field label={t("second-name")}><input name="second-name" maxLength={60} defaultValue={category?.secondName ?? ""} autoComplete="off" dir="auto" /></Field>
        <Choice name="color" label={t("color")} chosen={category?.color ?? "None"} options={["None", ...Colors].map(one => ({ value: one, words: t(`color.${one}` as RoomWord), className: colorOf(one === "None" ? null : one).trim() }))} />
        <Check name="active" defaultChecked={category?.isActive ?? true}>{t("is-shown")}</Check>
        <SendButton>{t("save")}</SendButton>
      </Form>
    </Sheet>
  );
}
