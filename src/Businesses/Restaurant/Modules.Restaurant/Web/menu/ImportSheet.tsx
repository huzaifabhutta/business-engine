import { useState } from "react";
import { ActionButton } from "@screens/shared/Form";
import { say, sayProblem } from "@screens/shared/messages";
import { Sheet } from "@screens/shared/Sheet";
import { readWorkbook, UnreadableFile } from "@screens/reports/readWorkbook";
import { ask, type MenuCheck, type MenuProblem, type MenuRow, type RoomWord, send, t } from "../connection";
import { columnName, exportMenu, toRows } from "./file";
import { taxCategories } from "./state";

interface Read { fileName: string; rows: MenuRow[]; ignored: string[]; check: MenuCheck }

/** A menu from a file. First it says what would change or what is wrong, and only then it changes something. */
export function ImportSheet({ readAgain, onClose }: { readAgain: () => Promise<void>; onClose: () => void }) {
  const [read, setRead] = useState<Read | null>(null);
  const [isReading, setReading] = useState(false);
  const choose = async (file: File | undefined) => {
    if (!file || isReading) return;
    setReading(true);
    setRead(null);
    try {
      const found = toRows(await readWorkbook(file));
      if (!found) return say(t("import.no-columns"), "bad");
      setRead({ fileName: file.name, ...found, check: await ask("restaurant.CheckMenuRows", { rows: found.rows }) });
    } catch (problem) {
      if (!(problem instanceof UnreadableFile)) throw problem;
      say(t("import.unreadable"), "bad");
    } finally { setReading(false); }
  };
  return (
    <Sheet title={t("import.title")} isWide onClose={onClose}>
      <p>{t("import.explain")}</p>
      <div className="picture">
        <label className={read ? undefined : "main"}>
          {t("import.select-file")}
          <input type="file" accept=".xlsx" className="file" aria-label={t("import.select-file")} disabled={isReading} onChange={event => { choose(event.target.files?.[0]).catch(sayProblem); event.target.value = ""; }} />
        </label>
        <ActionButton run={exportMenu}>{t("import.template")}</ActionButton>
      </div>
      {read && <Outcome {...read} />}
      {read && read.check.problems.length === 0 && read.check.added + read.check.changed > 0 && (
        <ActionButton className="main" run={async () => {
          const { added, changed } = await send("restaurant.ImportMenu", { rows: read.rows });
          await readAgain();
          onClose();
          say(t("import.done", { added, changed }));
        }}>{t("import.go")}</ActionButton>
      )}
    </Sheet>
  );
}

function Outcome({ fileName, ignored, check }: Read) {
  const { problems, added, changed, unchanged, addedGroups } = check;
  const rows = new Set(problems.map(p => p.row)).size;
  return (
    <section className="import-outcome">
      <h3><bdi>{fileName}</bdi></h3>
      {ignored.length > 0 && <p className="hint">{t("import.ignored", { names: ignored.join(", ") })}</p>}
      {problems.length === 0 ? (
        <dl className="figures">
          <div><dt>{t("import.added")}</dt><dd>{added}</dd></div>
          <div><dt>{t("import.changed")}</dt><dd>{changed}</dd></div>
          <div><dt>{t("import.unchanged")}</dt><dd>{unchanged}</dd></div>
          <div><dt>{t("import.added-categories")}</dt><dd>{addedGroups}</dd></div>
        </dl>
      ) : (
        <>
          <p className="warning" role="alert">{t("import.wrong", { count: rows })}</p>
          <div className="report">
            <table>
              <thead><tr><th scope="col">{t("import.row")}</th><th scope="col">{t("import.column")}</th><th scope="col">{t("import.correction")}</th></tr></thead>
              <tbody>{problems.map(p => <tr key={`${p.row} ${p.column} ${p.kind}`}><th scope="row">{p.row}</th><td>{columnName(p.column)}</td><td className="wraps">{textOf(p)}</td></tr>)}</tbody>
            </table>
          </div>
        </>
      )}
    </section>
  );
}

const textOf = ({ kind, otherRow }: MenuProblem): string =>
  t(`import.problem.${kind}` as RoomWord, kind === "Unknown" ? { names: taxCategories().join(", ") } : otherRow == null ? {} : { row: otherRow });
