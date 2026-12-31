// What customers see of an item besides its name: a few words and a picture.

import { type ReactNode, useEffect, useState } from "react";
import { type Answer, ask, send } from "../shared/engine";
import { Field } from "../shared/Form";
import { say, sayProblem } from "../shared/messages";
import { t } from "../shared/words";
import { type Picture, shrinkPicture } from "./picture";

type Seen = Pick<Answer<"ReadItemDescription">, "text" | "pictureKey">;
const Nothing: Seen = { text: null, pictureKey: null };

/** Gives the part of a form, and what saves it once the item itself is saved. "itemId" is null for a new item. */
export function usePresentation(itemId: string | null): { fields: ReactNode; save: (itemId: string) => Promise<void> } {
  const [before, setBefore] = useState<Seen | null>(itemId === null ? Nothing : null);
  const [text, setText] = useState("");

  // Undefined as long as nobody selected one, and null when it was removed.
  const [picture, setPicture] = useState<Picture | null | undefined>(undefined);
  useEffect(() => {
    if (itemId === null) return;

    // After a problem it stays closed, so that nobody writes over what they did not see.
    ask("ReadItemDescription", { itemId }).then(now => { setBefore(now); setText(now.text ?? ""); }, sayProblem);
  }, [itemId]);

  const choose = async (file: File | undefined) => {
    if (!file) return;
    try { setPicture(await shrinkPicture(file)); } catch { say(t("picture-unreadable"), "bad"); }
  };
  const kept = picture === undefined ? before?.pictureKey : null;
  return {
    fields: (
      <fieldset className="presentation">
        <legend>{t("for-guests")}</legend>
        <Field label={t("description")}><textarea rows={2} maxLength={300} placeholder={t("description-example")} disabled={!before} value={text} onChange={event => setText(event.target.value)} /></Field>
        <div className="picture">
          {picture ? <div className="picture-place" ref={place => place?.replaceChildren(picture.canvas)} /> : <div className="picture-place">{kept && <img src={`/v1/pictures/${kept}`} alt="" />}</div>}
          <div className="actions">
            <label>
              {t("choose-picture")}
              <input type="file" accept="image/*" className="file" aria-label={t("choose-picture")} onChange={event => { void choose(event.target.files?.[0]); event.target.value = ""; }} />
            </label>
            {(picture ?? kept) && <button type="button" onClick={() => setPicture(null)}>{t("remove-picture")}</button>}
          </div>
        </div>
      </fieldset>
    ),
    async save(id) {
      if (!before) return;
      const words = text.trim() || null;
      if (words !== (before.text ?? null)) await send("DescribeItem", { itemId: id, text: words });
      if (picture !== undefined && (picture !== null || before.pictureKey)) await send("ChangePicture", { itemId: id, jpeg: picture?.letters ?? null });
    },
  };
}
