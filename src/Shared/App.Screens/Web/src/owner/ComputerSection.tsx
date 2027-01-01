import { nameOfProgram } from "../../../Pages/shared/applications.js";
import { useChanges } from "../shared/changes";
import { dateAndTime } from "../shared/text";
import { useAnswer } from "../shared/useAnswer";
import { type Answer, ask, t } from "./connection";

/** Which computer sends the records of this branch. Support gives the licence key for another one. */
export function ComputerSection() {
  const [info, readAgain] = useAnswer(() => ask("ReadConnection"));
  useChanges(readAgain);
  return (
    <section>
      <h1>{t("computer")}</h1>
      {info && (
        <div className="facts">
          <p>{t(stateOf(info), { program: nameOfProgram() })}</p>
          {info.codeEndsAt && <p>{t("computer.open")} <bdi>{dateAndTime(info.codeEndsAt)}</bdi></p>}
        </div>
      )}
    </section>
  );
}

function stateOf({ isConnected, hasRecords }: Answer<"ReadConnection">) {
  if (hasRecords) return "computer.sending";
  return isConnected ? "computer.connected" : "computer.explain";
}
