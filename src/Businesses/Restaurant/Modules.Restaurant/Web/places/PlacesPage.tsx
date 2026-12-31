import { useState } from "react";
import { newId } from "@screens/shared/engine";
import { Check, Field, Form, SendButton } from "@screens/shared/Form";
import { say } from "@screens/shared/messages";
import { Sheet } from "@screens/shared/Sheet";
import { data, hasDisplay } from "../../Pages/data.js";
import { type Place, send, t } from "../connection";
import { categories, nextPosition, stationOf, useMenu } from "../menu/state";

const places = (): Place[] => data.places;

export function PlacesPage() {
  const readAgain = useMenu();
  const [open, setOpen] = useState<Place | "new" | null>(null);
  const outputs = (place: Place) => [place.hasScreen && t("screen"), place.hasPrinter && t("printer")].filter(Boolean).join(", ");
  return (
    <>
      <h1>{t("places")}</h1>
      <div className="filters"><button type="button" className="main" onClick={() => setOpen("new")}>{t("new-place")}</button></div>
      {places().length === 0 ? <p className="empty">{t("places.none")}</p> : (
        <div className="report customers menu-table">
          <table>
            <thead><tr><th scope="col">{t("menu.station")}</th><th scope="col">{t("menu.categories")}</th>{hasDisplay() && <th scope="col">{t("places.output")}</th>}</tr></thead>
            <tbody>
              {places().map(place => (
                <tr key={place.placeId} className={place.isActive ? undefined : "off"}>
                  <th scope="row"><button type="button" className="link" onClick={() => setOpen(place)}>{place.name}</button>{!place.isActive && <span className="badge">{t("hidden")}</span>}</th>
                  <td className="wraps">{categories().filter(c => place.groupIds.includes(c.groupId)).map(c => c.name).join(", ")}</td>
                  {hasDisplay() && <td>{outputs(place)}</td>}
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
      {open && <PlaceSheet place={open === "new" ? null : open} onClose={() => setOpen(null)} onSaved={readAgain} />}
    </>
  );
}

function PlaceSheet({ place, onClose, onSaved }: { place: Place | null; onClose: () => void; onSaved: () => Promise<void> }) {
  const [placeId] = useState(() => place?.placeId ?? newId());
  return (
    <Sheet title={place?.name ?? t("new-place")} onClose={onClose}>
      <Form onSend={async values => {
        // Without displays, every station prints, and nobody has to say so. What was said before stays for later.
        const [hasScreen, hasPrinter] = hasDisplay() ? [values.isOn("screen"), values.isOn("printer")] : [place?.hasScreen ?? false, place?.hasPrinter ?? true];
        await send("restaurant.SavePlace", { place: {
          placeId, name: values.text("name"), position: place?.position ?? nextPosition(places()), hasScreen, hasPrinter,
          isActive: place === null || values.isOn("active"), groupIds: categories().map(c => c.groupId).filter(id => values.isOn(`group-${id}`)),
        } });
        await onSaved();
        onClose();
        say(t("saved"));
      }}>
        <Field label={t("name")}><input name="name" required maxLength={60} defaultValue={place?.name} autoComplete="off" /></Field>
        <fieldset>
          <legend>{t("made-here")}</legend>
          <div className="segments">
            {categories().map(category => {
              const now = stationOf(category);
              return (
                <label key={category.groupId}>
                  <input type="checkbox" name={`group-${category.groupId}`} defaultChecked={place?.groupIds.includes(category.groupId)} />
                  <span>{category.name}{now && now.placeId !== place?.placeId && <small>{t("now-at", { name: now.name })}</small>}</span>
                </label>
              );
            })}
          </div>
        </fieldset>
        {hasDisplay() && <div className="pair"><Check name="screen" defaultChecked={place?.hasScreen ?? true}>{t("has-screen")}</Check><Check name="printer" defaultChecked={place?.hasPrinter ?? false}>{t("has-printer")}</Check></div>}
        {place && <Check name="active" defaultChecked={place.isActive}>{t("in-use")}</Check>}
        <SendButton>{t("save")}</SendButton>
      </Form>
    </Sheet>
  );
}
