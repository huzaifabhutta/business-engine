import { useState } from "react";
import { nameOfProgram } from "../../../Pages/shared/applications.js";
import { useChanges } from "../shared/changes";
import { ActionButton } from "../shared/Form";
import { Sheet } from "../shared/Sheet";
import { dateAndTime } from "../shared/text";
import { useAnswer } from "../shared/useAnswer";
import { type Answer, ask, send, t } from "./connection";

/** Which computer sends the records of this branch. As long as nothing was sent, the owner can connect another one. */
export function ComputerSection() {
  const [info, readAgain] = useAnswer(() => ask("ReadConnection"));
  const [created, setCreated] = useState<{ code: string; endsAt: string } | null>(null);
  useChanges(readAgain);
  const create = async () => {
    setCreated(await send("CreateConnectionCode", {}));
    await readAgain();
  };
  return (
    <section>
      <h1>{t("computer")}</h1>
      {info && (
        <div className="facts">
          <p>{t(stateOf(info), { program: nameOfProgram() })}</p>
          {info.codeEndsAt && <p>{t("computer.open")} <bdi>{dateAndTime(info.codeEndsAt)}</bdi></p>}
          {!info.hasRecords && <ActionButton run={create}>{t("computer.create")}</ActionButton>}
        </div>
      )}
      {created && (
        <Sheet title={t("computer")} onClose={() => setCreated(null)}>
          <p>{t("computer.enter", { program: nameOfProgram() })}</p>
          <p className="support-code">{created.code}</p>
          <p className="hint">{t("computer.once")} {t("access.ends")} <bdi>{dateAndTime(created.endsAt)}</bdi></p>
        </Sheet>
      )}
    </section>
  );
}

function stateOf({ isConnected, hasRecords }: Answer<"ReadConnection">) {
  if (hasRecords) return "computer.sending";
  return isConnected ? "computer.connected" : "computer.explain";
}
