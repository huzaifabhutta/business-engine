import { may } from "@screens/shared/engine";
import { ActionButton } from "@screens/shared/Form";
import { t } from "../connection";
import { switchGuestOrders } from "./switch";

/** While the module is off, this page says what it is for. */
export function CodesOff() {
  return (
    <section className="narrow">
      <h1>{t("codes")}</h1>
      <p>{t("codes.explain")}</p>
      {may("settings.change") ? <div className="actions"><ActionButton className="main" run={() => switchGuestOrders(true)}>{t("codes.start")}</ActionButton></div> : <p className="hint">{t("codes.ask-owner")}</p>}
    </section>
  );
}
