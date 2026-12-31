import { useState } from "react";
import { count } from "@pages/shared/amounts.js";
import { FrameTools } from "@screens/frame/Frame";
import { Icon } from "@screens/shared/Icon";
import { Sheet } from "@screens/shared/Sheet";
import { openSoldOut, soldOutWords } from "../../Pages/sold-out.js";
import { type Place, t } from "../connection";
import { DishName, type Language, languages } from "./DishName";
import { RecallSheet } from "./RecallSheet";
import { AllStations, type Crossed, finishedOnes, type Ticket, totalsOf } from "./tickets";
import type { useSound } from "./useSound";

interface KitchenMenuProps {
  places: Place[];

  /** The station that this screen shows, or all of them. */
  chosen: string;
  choose: (id: string) => void;
  language: Language;
  setLanguage: (language: Language) => void;
  sound: ReturnType<typeof useSound>;
  tickets: Ticket[];
  crossed: Crossed;
  recall: (tickets: Ticket[]) => Promise<void>;
  onClose: () => void;
}

/** What is needed now and then. It would only take room from the orders. */
export function KitchenMenu({ places, chosen, choose, language, setLanguage, sound, tickets, crossed, recall, onClose }: KitchenMenuProps) {
  const [open, setOpen] = useState<"totals" | "recall" | null>(null);
  const finished = finishedOnes(tickets);
  const totals = totalsOf(tickets, crossed);
  if (open === "recall") return <RecallSheet jobs={finished} recall={recall} onClose={onClose} />;
  if (open === "totals") return (
    <Sheet title={t("to-make")} onClose={onClose}>
      <ul className="to-make">{totals.map(({ line, quantity }) => <li key={line.name}><b>{count(quantity / 1000)}</b><span><DishName line={line} language={language} /></span></li>)}</ul>
      {totals.length === 0 && <p className="empty">{t("kitchen-empty")}</p>}
    </Sheet>
  );
  return (
    <Sheet title={t("menu")} onClose={onClose}>
      <div className="kitchen-menu">
        {places.length > 1 && (
          <label className="field"><span>{t("kitchen.station")}</span>
            <select value={chosen} onChange={event => choose(event.target.value)}>
              <option value={AllStations}>{t("kitchen.all")}</option>
              {places.map(place => <option key={place.placeId} value={place.placeId}>{place.name}</option>)}
            </select>
          </label>
        )}
        <label className="field"><span>{t("kitchen.names")}</span>
          <select value={language} onChange={event => setLanguage(event.target.value as Language)}>
            {languages.map(one => <option key={one} value={one}>{t(`kitchen.language-${one}`)}</option>)}
          </select>
        </label>
        <button type="button" onClick={() => setOpen("totals")}>{t("to-make")}</button>
        <button type="button" disabled={finished.length === 0} onClick={() => setOpen("recall")}>{t("bring-back")}</button>
        <button type="button" onClick={() => { onClose(); void openSoldOut(); }}>{soldOutWords()}</button>
        <button type="button" className="with-icon" aria-pressed={sound.isOn} onClick={sound.turn}><Icon name={sound.isOn ? "sound" : "silent"} />{t(sound.isOn ? "sound-on" : "sound-off")}</button>
        <FrameTools />
      </div>
    </Sheet>
  );
}
