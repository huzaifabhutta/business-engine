import { count } from "@pages/shared/amounts.js";
import { ActionButton } from "@screens/shared/Form";
import { Sheet } from "@screens/shared/Sheet";
import { t } from "../connection";
import { isCancelled, type Ticket, titleOf } from "./tickets";

/** What was finished last. Somebody can have pressed the wrong ticket. */
export function RecallSheet({ jobs, recall, onClose }: { jobs: Ticket[][]; recall: (tickets: Ticket[]) => Promise<void>; onClose: () => void }) {
  return (
    <Sheet title={t("finished")} onClose={onClose}>
      <div className="recall">
        {jobs.map(tickets => (
          <div key={tickets[0]!.number} className="row" data-finished={tickets[0]!.number}>
            <div>
              <strong>{titleOf(tickets[0]!)}</strong>
              <small>{isCancelled(tickets[0]!) && `${t("do-not-make")} · `}{tickets.flatMap(ticket => ticket.lines).map(line => `${count(line.quantity)} × ${line.name}`).join(" · ")}</small>
            </div>
            <ActionButton run={async () => { await recall(tickets); onClose(); }}>{t("bring-back")}</ActionButton>
          </div>
        ))}
      </div>
    </Sheet>
  );
}
