import type { ReactNode } from "react";
import * as api from "@pages/shared/api.js";
import { tell } from "@pages/shared/words.js";
import type { Site } from "@screens/shared/engine";
import { useAnswer } from "@screens/shared/useAnswer";
import { data } from "../../Pages/data.js";
import { type Code, t } from "../connection";
import { drawCodes } from "./spots";

/** The cards to put on the tables: all of them, or one. */
export function CodePrint({ tableId }: { tableId: string | null }) {
  const address: string | null = api.onlineAddress();
  const [codes] = useAnswer(() => address ? drawCodes(tableId, address) : Promise.resolve([]));
  return (
    <>
      <div className="actions no-print">
        <button type="button" onClick={() => { location.hash = "#/codes"; }}>{t("back")}</button>
        <button type="button" className="main" disabled={!codes?.length} onClick={() => window.print()}>{t("codes.print")}</button>
        <p className="hint">{t("codes.paper")}</p>
      </div>
      {!address && <p className="warning">{t("codes.offline")}</p>}
      <div className="code-cards">{codes?.map(code => <Card key={code.spotId} code={code} />)}</div>
    </>
  );
}

/** In both languages, because nobody knows who will sit there. */
function Card({ code }: { code: Code }): ReactNode {
  return (
    <section className="code-card">
      <p className="code-business" dir="auto">{(data.site as Site | null)?.businessName}</p>
      <Drawing code={code} />
      <p className="code-table" dir="auto">{code.name}</p>
      <p lang="en" dir="ltr">{tell("en", {}, "codes.scan")}</p>
      <p lang="ur" dir="rtl">{tell("ur", {}, "codes.scan")}</p>
    </section>
  );
}

/** As lines from rows of 0 and 1, not as a picture, so that it is sharp in every size and on every printer. */
function Drawing({ code: { rows, link } }: { code: Code }) {
  const path = rows.map((row, y) => [...row.matchAll(/1+/g)].map(run => `M${run.index} ${y}h${run[0].length}v1h-${run[0].length}z`).join("")).join("");
  return <svg className="qr" viewBox={`0 0 ${rows.length} ${rows.length}`} role="img" aria-label={link} shapeRendering="crispEdges"><path d={path} /></svg>;
}
