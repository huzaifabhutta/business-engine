// Who else can look at the business over the internet: other owners, and support for one day.

import { useRef, useState } from "react";
import { useChanges } from "../shared/changes";
import { type Person, person, type Site } from "../shared/engine";
import { ActionButton } from "../shared/Form";
import { say } from "../shared/messages";
import { Sheet } from "../shared/Sheet";
import { dateAndTime } from "../shared/text";
import { useAnswer } from "../shared/useAnswer";
import { ComputerSection } from "./ComputerSection";
import { ask, send, t } from "./connection";

interface Invitation { name: string; address: string; endsAt: string }

export function AccessPage({ site }: { site: Site }) {
  const [invitation, setInvitation] = useState<Invitation | null>(null);
  const invite = async ({ userId, name }: Person) => {
    const { link, endsAt } = await send("InviteOwner", { userId });
    setInvitation({ name, address: location.origin + link, endsAt });
  };
  return (
    <>
      <section>
        <h1>{t("access.owners")}</h1>
        <div className="rows">
          {site.staff.filter(one => one.role === "Owner").map(owner => (
            <div key={owner.userId} className="row">
              <strong>{owner.name}</strong>
              {owner.userId === person()?.userId ? <span>{t("access.you")}</span> : <ActionButton run={() => invite(owner)}>{t("access.invite")}</ActionButton>}
            </div>
          ))}
        </div>
        <p className="hint">{t("access.owners-hint")}</p>
      </section>
      <ComputerSection />
      <Support />
      {invitation && <InvitationSheet {...invitation} onClose={() => setInvitation(null)} />}
    </>
  );
}

function InvitationSheet({ name, address, endsAt, onClose }: Invitation & { onClose: () => void }) {
  const field = useRef<HTMLInputElement>(null);
  return (
    <Sheet title={name} onClose={onClose}>
      <p>{t("access.send")}</p>
      <input ref={field} readOnly value={address} dir="ltr" aria-label={t("access.link")} />
      <ActionButton className="main" run={async () => {
        field.current?.select();
        await navigator.clipboard.writeText(address);
        say(t("access.copied"));
      }}>{t("access.copy")}</ActionButton>
      <p className="hint">{t("access.ends")} <bdi>{dateAndTime(endsAt)}</bdi></p>
    </Sheet>
  );
}

function Support() {
  const [info, readAgain] = useAnswer(() => ask("ReadSupport"));
  const [code, setCode] = useState<string | null>(null);
  useChanges(readAgain);
  const allow = async () => {
    setCode((await send("AllowSupport", {})).code);
    await readAgain();
  };
  const end = async () => {
    await send("EndSupport", {});
    await readAgain();
    say(t("support.ended"));
  };
  return (
    <section>
      <h1>{t("support")}</h1>
      <p>{t("support.explain")}</p>
      {info && (
        <div className="facts">
          {info.allowedUntil
            ? <><p className="warning">{t("support.allowed")} <bdi>{dateAndTime(info.allowedUntil)}</bdi></p><ActionButton className="danger" run={end}>{t("support.end")}</ActionButton></>
            : <ActionButton run={allow}>{t("support.allow")}</ActionButton>}
          {info.visits.length > 0 && (
            <>
              <h2>{t("support.visits")}</h2>
              <div className="rows">
                {info.visits.map(visit => (
                  <div key={visit.startedAt} className="row"><div><strong>{visit.visitor}</strong><small><bdi>{dateAndTime(visit.startedAt)}</bdi></small></div><bdi>{visit.reason}</bdi></div>
                ))}
              </div>
            </>
          )}
        </div>
      )}
      {code && (
        <Sheet title={t("support")} onClose={() => setCode(null)}>
          <p>{t("support.read-out")}</p>
          <p className="support-code">{code}</p>
          <p className="hint">{t("support.once")}</p>
        </Sheet>
      )}
    </section>
  );
}
