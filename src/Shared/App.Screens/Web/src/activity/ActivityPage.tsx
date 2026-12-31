// Who did what. It only reads, because nobody can change the log.

import { useState } from "react";
import type { Guide } from "../reports";
import { download, titleOf } from "../reports/export";
import { type Period, Periods } from "../reports/Periods";
import { useChanges } from "../shared/changes";
import { type Answer, ask, database, type Site } from "../shared/engine";
import { ActionButton } from "../shared/Form";
import { dateAndTime, dayText } from "../shared/text";
import { useAnswer } from "../shared/useAnswer";
import { t } from "../shared/words";
import { actionName, actionsOf, type Group, groupNames, isGroup } from "./actions";
import { type Entry, factTexts } from "./facts";

const Everyone = "all";

// More than this is a file that nobody reads.
const MostExported = 10_000;

interface Filter extends Period { userId: string | null; group: Group | null }

interface ActivityPageProps { site: Site; guide: Guide; args: string[] }

export function ActivityPage({ site, guide, args: [from, to, user, group] }: ActivityPageProps) {
  const [start] = useAnswer(async () => {
    const [day, people] = await Promise.all([ask("ReadOpenDay"), ask("ListStaffNames")]);
    return { today: day.businessDate, people };
  });
  if (!start) return null;
  const filter: Filter = { from: from ?? start.today, to: to ?? start.today, userId: user === undefined || user === Everyone ? null : user, group: isGroup(group) ? group : null };
  const change = (next: Partial<Filter>) => {
    const { from, to, userId, group } = { ...filter, ...next };
    location.hash = `#/activity/${from}/${to}/${userId ?? Everyone}/${group ?? Everyone}`;
  };
  return (
    <>
      <h1>{t("activity")}</h1>
      <p className="on-paper">{database()?.isTest && <strong>{t("environment.notice")} </strong>}{site.businessName}, {site.siteName} · <bdi>{dayText(filter.from)}</bdi> – <bdi>{dayText(filter.to)}</bdi></p>
      <Periods period={filter} today={start.today} onChange={change}>
        <select aria-label={t("column.Operator")} value={filter.userId ?? ""} onChange={event => change({ userId: event.target.value || null })}>
          <option value="">{t("activity.everyone")}</option>
          {start.people.map(({ userId, name }) => <option key={userId} value={userId}>{name}</option>)}
        </select>
        <select aria-label={t("activity.action")} value={filter.group ?? ""} onChange={event => change({ group: isGroup(event.target.value) ? event.target.value : null })}>
          <option value="">{t("activity.group.all")}</option>
          {groupNames.map(name => <option key={name} value={name}>{t(`activity.group.${name}`)}</option>)}
        </select>
      </Periods>
      <Entries key={Object.values(filter).join()} filter={filter} guide={guide} />
    </>
  );
}

function Entries({ filter, guide }: { filter: Filter; guide: Guide }) {
  const read = (after: string | null) =>
    ask("SearchActivity", { from: filter.from, to: filter.to, userId: filter.userId, actions: actionsOf(filter.group, guide.activities ?? {}), after });
  const [first, readAgain] = useAnswer(() => read(null));
  const [older, setOlder] = useState<Answer<"SearchActivity">[]>([]);

  // Whoever reads further down does not want the list to move.
  useChanges(() => older.length === 0 ? readAgain() : null);
  if (!first) return null;
  const pages = [first, ...older];
  const next = pages.at(-1)?.next ?? null;
  const save = async () => {
    const rows: Entry[] = [];
    for (let after: string | null = null, isFirst = true; (isFirst || after !== null) && rows.length < MostExported; isFirst = false) {
      const page: Answer<"SearchActivity"> = await read(after);
      rows.push(...page.entries);
      after = page.next;
    }

    download(filter.from, filter.to, {
      title: titleOf(t("activity")), isRightToLeft: document.dir === "rtl",
      columns: [t("activity.time"), t("column.Operator"), t("activity.action"), t("activity.about"), t("activity.details")].map(title => ({ title, kind: "Text" })),
      rows: rows.map(entry => [dateAndTime(entry.at), personOf(entry), actionName(entry.action), aboutOf(entry, guide), factTexts(entry).join("; ")]),
      sums: null,
    });
  };
  const entries = pages.flatMap(page => page.entries);
  if (entries.length === 0) return <p className="empty">{t("activity.empty")}</p>;
  return (
    <>
      <div className="actions">
        <ActionButton run={save}>{t("reports.export")}</ActionButton>
        <button type="button" onClick={() => window.print()}>{t("reports.print")}</button>
      </div>
      <div className="report activity">
        <table>
          <thead><tr><th scope="col">{t("activity.time")}</th><th scope="col">{t("column.Operator")}</th><th scope="col">{t("activity.action")}</th><th scope="col">{t("activity.details")}</th></tr></thead>
          <tbody>{entries.map((entry, i) => <Row key={i} entry={entry} about={aboutOf(entry, guide)} />)}</tbody>
        </table>
      </div>
      {next !== null && <ActionButton run={async () => { const page = await read(next); setOlder(pages => [...pages, page]); }}>{t("activity.older")}</ActionButton>}
    </>
  );
}

const personOf = ({ person }: Entry): string => person ?? t("activity.program");

// Whoever signs in does it to themselves, which needs no second mention.
const aboutOf = ({ subject, person, orderAttributes }: Entry, { placeOf }: Guide): string =>
  [orderAttributes ? placeOf({ attributes: orderAttributes }) : null, subject === person ? null : subject].filter(Boolean).join(" · ");

function Row({ entry, about }: { entry: Entry; about: string }) {
  return (
    <tr>
      <td><bdi>{dateAndTime(entry.at)}</bdi></td>
      <td><bdi>{personOf(entry)}</bdi></td>
      <th scope="row">{actionName(entry.action)}</th>
      <td>{about && <strong>{about}</strong>}{factTexts(entry).map((text, i) => <div key={i}>{text}</div>)}</td>
    </tr>
  );
}
