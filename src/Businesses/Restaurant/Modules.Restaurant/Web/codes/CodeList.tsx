import { useState } from "react";
import * as api from "@pages/shared/api.js";
import { useChanges } from "@screens/shared/changes";
import { may } from "@screens/shared/engine";
import { Form, SendButton } from "@screens/shared/Form";
import { say, sayProblem } from "@screens/shared/messages";
import { Sheet } from "@screens/shared/Sheet";
import { useAnswer } from "@screens/shared/useAnswer";
import { data } from "../../Pages/data.js";
import { type Area, ask, send, type Table, t } from "../connection";
import { activeTables } from "./spots";
import { switchGuestOrders } from "./switch";

const print = (tableId?: string) => { location.hash = tableId ? `#/codes/print/${tableId}` : "#/codes/print"; };

export function CodeList() {
  const [answer, readAgain] = useAnswer(() => Promise.all([ask("selfordering.ListSpots"), ask("selfordering.ReadAcceptance")]));
  useChanges(type => type === null || /^(selfordering|restaurant\.(save-(table|area)|arrange-area))/.test(type) ? readAgain() : null);
  const [replaced, setReplaced] = useState<Table | null>(null);
  const [isStopping, setStopping] = useState(false);
  if (!answer) return null;
  const [spots, seesEach] = answer;
  const isOnline = Boolean(api.onlineAddress());
  const tables = activeTables();
  const hasCode = (table: Table) => spots.some(s => s.spot.spotId === table.tableId);
  const areas = (data.areas as Area[]).flatMap(area => tables.filter(table => table.areaId === area.areaId).map(table => ({ area, table })));
  const choose = async (staffSeeEachOrder: boolean) => {
    try {
      await send("selfordering.ChooseAcceptance", { staffSeeEachOrder });
      say(t("saved"));
    } catch (problem) { sayProblem(problem); }
    await readAgain();
  };
  return (
    <>
      <div className="actions"><button type="button" onClick={() => { location.hash = "#/plan"; }}>{t("back")}</button></div>
      <h1>{t("codes")}</h1>
      <p className="hint">{t("codes.explain")}</p>
      {!isOnline && <p className="warning">{t("codes.offline")}</p>}
      <div className="filters"><button type="button" className="main" disabled={tables.length === 0 || !isOnline} onClick={() => print()}>{t("codes.print-all")}</button></div>
      {tables.length === 0 ? <p className="empty">{t("no-tables")}</p> : (
        <div className="report customers menu-table">
          <table>
            <thead><tr><th scope="col">{t("codes.table")}</th><th scope="col">{t("area")}</th><th scope="col">{t("codes.status")}</th><td /></tr></thead>
            <tbody>
              {areas.map(({ area, table }) => (
                <tr key={table.tableId}>
                  <th scope="row">{t("table", { name: table.name })}</th>
                  <td>{area.name}</td>
                  <td className="wraps">{t(hasCode(table) ? "codes.has" : "codes.has-none")}</td>
                  <td className="row-actions">
                    <button type="button" className="quiet" disabled={!isOnline} onClick={() => print(table.tableId)}>{t("codes.print")}</button>
                    {hasCode(table) && <button type="button" className="quiet" onClick={() => setReplaced(table)}>{t("codes.replace")}</button>}
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
      <section>
        <h2>{t("codes.confirmation")}</h2>
        <label className="check"><input type="checkbox" checked={seesEach} onChange={event => void choose(event.target.checked)} /><span>{t("codes.see-each")}<small className="block">{t("codes.see-each-explain")}</small></span></label>
      </section>
      {may("settings.change") && <div className="actions"><button type="button" className="quiet" onClick={() => setStopping(true)}>{t("codes.stop")}</button></div>}
      {replaced && <ReplaceSheet table={replaced} isOnline={isOnline} onClose={() => setReplaced(null)} />}
      {isStopping && (
        <Sheet title={t("codes.stop")} onClose={() => setStopping(false)}>
          <Form onSend={() => switchGuestOrders(false)}><p>{t("codes.stop-explain")}</p><SendButton className="danger">{t("codes.stop")}</SendButton></Form>
        </Sheet>
      )}
    </>
  );
}

function ReplaceSheet({ table, isOnline, onClose }: { table: Table; isOnline: boolean; onClose: () => void }) {
  return (
    <Sheet title={t("table", { name: table.name })} onClose={onClose}>
      <Form onSend={async () => {
        await send("selfordering.ReplaceCode", { spotId: table.tableId });
        onClose();
        if (isOnline) print(table.tableId);
        say(t("codes.replaced"));
      }}>
        <p>{t("codes.replace-explain")}</p>
        <SendButton className="danger">{t("codes.replace")}</SendButton>
      </Form>
    </Sheet>
  );
}
