// Over the internet there is no printer whose letters could be drawn, so the receipt looks as it does on a screen.

import { useDeferredValue, useEffect, useState } from "react";
import { connect } from "../shared/engine";
import { useAnswer } from "../shared/useAnswer";
import { t } from "../shared/words";
import { Paper } from "../till/Paper";
import { readPicture } from "../till/receipt-picture";
import type { Commands, Queries } from "../../generated/online";

const { ask } = connect<Commands, Queries>();

export function PreviewOnline({ logo, closingLine }: { logo: string | null; closingLine: string }) {
  const line = useDeferredValue(closingLine);
  const [receipt] = useAnswer(() => ask("ReadSampleReceipt", { closingLine: line }), undefined, { about: line });
  const [picture, setPicture] = useState<ImageBitmap | null>(null);
  useEffect(() => {
    let isLatest = true;
    readPicture(logo).then(read => { if (isLatest) setPicture(read); });
    return () => { isLatest = false; };
  }, [logo]);

  // The rest of this page is about the site, so a second heading of the business would only confuse.
  return <div className="paper-place"><h2>{t("receipt-look.preview")}</h2>{receipt && <Paper key={logo} receipt={receipt} logo={logo ? picture : null} />}</div>;
}
