import { ActionButton } from "@screens/shared/Form";
import { say } from "@screens/shared/messages";
import { useAnswer } from "@screens/shared/useAnswer";
import { type ReactNode, useState } from "react";
import { ask, type Branch, type BusinessPage as Answer, type Key, type RecoveryKey } from "./service";
import { AddBranchSheet, ConfirmSheet, ContactSheet, KeySheet, LinkSheet, PaymentSheet, RecoverySheet } from "./sheets";
import { ago, day, dayOf, explainNeed, many, rupees, wayText } from "./words";

type Open =
  | { sheet: "payment" | "contact" | "branch" }
  | { sheet: "replace" | "stop"; branch: Branch }
  | { sheet: "key"; made: Key; isReplacement?: boolean }
  | { sheet: "recovery"; branch: Branch; keys: RecoveryKey[] }
  | { sheet: "link"; link: string; endsAt: string };

function branchText({ isConnected, keyEndsAt, version, isStopped, waitingInvoices }: Branch): string {
  if (!isConnected) return keyEndsAt ? `Not connected yet. Its licence key works until ${day(dayOf(keyEndsAt))}.` : "Not connected yet";
  return ["PC connected", version && `version ${version}`, isStopped && "licence stopped", waitingInvoices > 0 && `${many(waitingInvoices, "invoice")} waiting for the tax authority`].filter(Boolean).join(", ");
}

export function BusinessPage({ businessId, isAdmin }: { businessId: string; isAdmin: boolean }) {
  const [answer, readAgain] = useAnswer(() => ask("ReadBusiness", { businessId }), 60_000);
  const [open, setOpen] = useState<Open | null>(null);
  const back = <a className="back" href="#/">Businesses</a>;
  if (!answer) return back;

  const { business, sites, payments } = answer;
  const close = () => setOpen(null);
  const done = async () => { close(); await readAgain(); };
  const showKey = async (made: Key, isReplacement?: boolean) => { setOpen({ sheet: "key", made, isReplacement }); await readAgain(); };
  return (
    <>
      {back}
      <div className="top">
        <div><h1>{business.name}</h1><p>{[business.ownerName, business.phone].filter(Boolean).join(", ") || "Nobody wrote down whom to call"}</p></div>
        {isAdmin && <button type="button" onClick={() => setOpen({ sheet: "contact" })}>Edit</button>}
      </div>
      {business.needs.map(need => {
        const { title, explain, isUrgent } = explainNeed(need, business);
        return (
          <div className={isUrgent ? "fix" : "fix wait"} key={`${need.code} ${need.site}`}>
            <div><b>{title}</b>{explain}</div>
            {isAdmin && need.code.startsWith("payment.") && <button type="button" className="dark" onClick={() => setOpen({ sheet: "payment" })}>Record payment</button>}
          </div>
        );
      })}
      <Facts answer={answer}>
        {isAdmin && <ActionButton run={async () => setOpen({ sheet: "link", ...await ask("InviteOwner", { businessId }) })}>{answer.hasOwnerJoined ? "Invite again" : "Invite owner"}</ActionButton>}
      </Facts>

      <h3>Branches{isAdmin && <button type="button" className="quiet" onClick={() => setOpen({ sheet: "branch" })}>Add branch</button>}</h3>
      <ul className="listing">
        {sites.map(branch => {
          const site = { businessId, siteId: branch.siteId };
          return (
            <li className="listed" key={branch.siteId}>
              <span><b>{branch.name}</b><small>{branchText(branch)}</small></span>
              <span className="buttons">
                {isAdmin && branch.hasRecoveryKey && <ActionButton run={async () => setOpen({ sheet: "recovery", branch, keys: await ask("ShowRecoveryKeys", site) })}>Recovery key</ActionButton>}
                {branch.hasRecords ? <button type="button" onClick={() => setOpen({ sheet: "replace", branch })}>Replace PC</button>
                  : isAdmin && <ActionButton className="dark" run={async () => showKey(await ask("CreateKey", site))}>{branch.keyEndsAt ? "Create new key" : "Create licence key"}</ActionButton>}
                {isAdmin && branch.isConnected && (branch.isStopped
                  ? <ActionButton run={async () => { await ask("StopLicence", { ...site, isStopped: false }); await readAgain(); say("The licence continues"); }}>Continue licence</ActionButton>
                  : <button type="button" className="warn" onClick={() => setOpen({ sheet: "stop", branch })}>Stop licence</button>)}
              </span>
            </li>
          );
        })}
      </ul>

      {isAdmin && (
        <>
          <h3>Payments<button type="button" className="quiet" onClick={() => setOpen({ sheet: "payment" })}>Record payment</button></h3>
          {payments.length === 0 ? <p className="soft">No payment yet</p> : (
            <ul className="listing">
              {payments.map((payment, at) => (
                <li className="listed" key={payments.length - at}>
                  <span><b>{rupees(payment.amount)}</b><small>{wayText(payment.way)} on {day(payment.paidOn)}, recorded by {payment.recordedBy}{payment.note && `. ${payment.note}`}</small></span>
                  <small>Paid until {day(payment.paidUntil)}</small>
                </li>
              ))}
            </ul>
          )}
        </>
      )}

      {open?.sheet === "payment" && <PaymentSheet business={business} usual={payments.find(payment => Number(payment.amount) > 0)?.amount} onDone={done} onClose={close} />}
      {open?.sheet === "contact" && <ContactSheet business={business} onDone={done} onClose={close} />}
      {open?.sheet === "branch" && <AddBranchSheet business={business} onAdded={made => void showKey(made)} onClose={close} />}
      {open?.sheet === "key" && <KeySheet made={open.made} phone={business.phone} isReplacement={open.isReplacement} onClose={close} />}
      {open?.sheet === "recovery" && <RecoverySheet place={`${business.name}, ${open.branch.name}`} keys={open.keys} onClose={close} />}
      {open?.sheet === "link" && <LinkSheet title="Invitation for the owner" about={`Send it only to the owner. It works once, until ${day(dayOf(open.endsAt))}.`} link={open.link} phone={business.phone} onClose={close} />}
      {open?.sheet === "replace" && (
        <ConfirmSheet title={`Replace the PC of ${open.branch.name}?`} go="Create key" onClose={close}
          run={async () => showKey(await ask("ReplaceComputer", { businessId, siteId: open.branch.siteId }), true)}>
          <p>The new PC gets all records from the online backup. The old PC works until then, and stops for good when the new one is connected.</p>
          <p>{open.branch.lastBackupAt ? `The last records arrived ${ago(open.branch.lastBackupAt)}.` : "No records arrived yet."} Anything newer is only on the old PC.</p>
        </ConfirmSheet>
      )}
      {open?.sheet === "stop" && (
        <ConfirmSheet title={`Stop the licence of ${open.branch.name}?`} go="Stop licence" onClose={close}
          run={async () => { await ask("StopLicence", { businessId, siteId: open.branch.siteId, isStopped: true }); await done(); }}>
          <p>The licence is no longer renewed. When it runs out, at the latest after 35 days, this branch cannot start new orders. Open orders and records go on.</p>
        </ConfirmSheet>
      )}
    </>
  );
}

function Facts({ answer: { business, sites, hasOwnerJoined }, children }: { answer: Answer; children: ReactNode }) {
  const { paidUntil, isFree, lastBackupAt, ownerName } = business;
  return (
    <div className="facts">
      <div className="fact">
        <span>{isFree && paidUntil ? "Free until" : "Paid until"}</span>
        <strong>{paidUntil ? day(paidUntil, "short") : "Not yet"}</strong>
        <span>{paidUntil ? "All branches" : "The 30 free days start with the first sale"}</span>
      </div>
      <div className="fact">
        <span>Online backup</span>
        <strong>{lastBackupAt ? ago(lastBackupAt) : "None yet"}</strong>
        <span>{!lastBackupAt ? "No records arrived" : sites.length > 1 ? "The branch that is the furthest behind" : "The last records that arrived"}</span>
      </div>
      <div className="fact"><span>Owner online</span><strong>{hasOwnerJoined ? "Joined" : "Not yet"}</strong><span>{ownerName}</span>{children}</div>
    </div>
  );
}
