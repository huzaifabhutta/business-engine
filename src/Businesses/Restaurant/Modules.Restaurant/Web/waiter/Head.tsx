import type { ReactNode } from "react";
import { t } from "../connection";

/** The way back, where this is, and one more thing at the end of the line. */
export function Head({ title, back, children }: { title: string; back: () => void; children?: ReactNode }) {
  return (
    <div className="hand-head">
      <button type="button" className="quiet round" aria-label={t("back")} onClick={back}>←</button>
      <h1>{title}</h1>
      {children}
    </div>
  );
}
