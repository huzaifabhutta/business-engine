// The logo and the closing line of receipts, beside the picture that a printer would get.

import { type ChangeEvent, lazy, useEffect, useRef, useState } from "react";
import { drawPicture } from "../../../Pages/shared/base64.js";
import { ask, onSite, send } from "../shared/engine";
import { Field, Form, SendButton } from "../shared/Form";
import { say, sayProblem } from "../shared/messages";
import { useAnswer } from "../shared/useAnswer";
import { t } from "../shared/words";
import { shrinkLogo } from "./logo";

// Long enough that not every letter draws a new picture.
const Pause = 250;

export function ReceiptLook({ isFixed }: { isFixed: boolean }) {
  const [saved] = useAnswer(() => ask("ReadReceiptDesign"));
  return saved && <Chooser saved={saved} isFixed={isFixed} />;
}

function Chooser({ saved, isFixed }: { saved: { logo: string | null; closingLine: string | null }; isFixed: boolean }) {
  const [logo, setLogo] = useState(saved.logo);
  const [closingLine, setClosingLine] = useState(saved.closingLine ?? "");
  const choose = (event: ChangeEvent<HTMLInputElement>) => {
    const file = event.target.files?.[0];

    // The same file can be chosen again after it was removed.
    event.target.value = "";
    if (file) shrinkLogo(file).then(setLogo, () => say(t("picture-unreadable"), "bad"));
  };
  return (
    <section>
      <h1>{t("receipt-look")}</h1>
      <div className="receipt-look">
        <Form className="card profile" onSend={async () => {
          await send("SaveReceiptDesign", { logo, closingLine });
          say(t("profile.saved"));
        }}>
          <fieldset>
            <legend>{t("receipt-look.logo")}</legend>
            <p className="hint">{t("receipt-look.logo-hint")}</p>
            {!isFixed && (
              <div className="picture"><div className="actions">
                <label>{t("choose-picture")}<input type="file" accept="image/*" className="file" aria-label={t("choose-picture")} onChange={choose} /></label>
                {logo && <button type="button" onClick={() => setLogo(null)}>{t("remove-picture")}</button>}
              </div></div>
            )}
          </fieldset>
          <Field label={t("receipt-look.closing")} hint={t("receipt-look.closing-hint")}>
            <input name="closingLine" value={closingLine} onChange={event => setClosingLine(event.target.value)} maxLength={120} autoComplete="off" dir="auto" disabled={isFixed} />
          </Field>
          {!isFixed && <SendButton>{t("save")}</SendButton>}
        </Form>
        {onSite() ? <Preview logo={logo} closingLine={closingLine} /> : <PreviewOnline logo={logo} closingLine={closingLine} />}
      </div>
    </section>
  );
}

const PreviewOnline = lazy(async () => ({ default: (await import("./PreviewOnline")).PreviewOnline }));

/** As the printer of the site would print it. */
function Preview({ logo, closingLine }: { logo: string | null; closingLine: string }) {
  const place = useRef<HTMLCanvasElement>(null);
  useEffect(() => {
    let isLatest = true;
    const timer = setTimeout(async () => {
      try {
        const picture = await ask("DrawSampleReceipt", { logo, closingLine });
        if (isLatest && place.current) await drawPicture(picture, "image/png", place.current);
      } catch (problem) { if (isLatest) sayProblem(problem); }
    }, Pause);
    return () => { isLatest = false; clearTimeout(timer); };
  }, [logo, closingLine]);
  return <div className="paper-place"><h2>{t("receipt-look.preview")}</h2><canvas ref={place} className="paper" role="img" aria-label={t("receipt-look.preview")} /></div>;
}
