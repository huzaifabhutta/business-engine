import { Check, Form, SendButton } from "@screens/shared/Form";
import { say } from "@screens/shared/messages";
import { Sheet } from "@screens/shared/Sheet";
import { useAnswer } from "@screens/shared/useAnswer";
import { useState } from "react";
import { ask, type Business, type Update } from "./service";
import { ConfirmSheet } from "./sheets";
import { many } from "./words";

const branches = (businesses: Business[]) => businesses.flatMap(business => business.sites.filter(site => site.isConnected).map(site => ({ ...site, business: business.name })));

function stateText({ toEveryone, sites, version }: Update, businesses: Business[]): string {
  const all = branches(businesses);
  const have = all.filter(site => site.version === version).length;
  const sent = toEveryone ? "Sent to all" : sites.length > 0 ? `Sent to ${many(sites.length, "branch", "branches")}` : "Sent to nobody";
  return `${sent}. Installed at ${have} of ${many(all.length, "branch", "branches")}.`;
}

export function UpdatesPage() {
  const [updates, readAgain] = useAnswer(() => ask("ListUpdates"));
  const [businesses] = useAnswer(() => ask("ListBusinesses"));
  const [open, setOpen] = useState<{ sheet: "some" | "all" | "withdraw"; update: Update } | null>(null);
  if (!updates || !businesses) return null;

  const close = () => setOpen(null);
  const done = async (words: string) => { close(); await readAgain(); say(words); };
  return (
    <>
      <div className="top"><div><h1>Updates</h1><p>Send a new version to a few branches first. Look at them the next day, then send it to all.</p></div></div>
      {updates.length === 0 && <p className="soft">No version was published yet.</p>}
      <ul className="listing">
        {updates.map(update => (
          <li className="listed" key={update.release}>
            <span><b>{update.release}</b><small>{stateText(update, businesses)}</small></span>
            <span className="buttons">
              {!update.toEveryone && <button type="button" className="dark" onClick={() => setOpen({ sheet: "some", update })}>Send to selected</button>}
              {!update.toEveryone && <button type="button" onClick={() => setOpen({ sheet: "all", update })}>Send to all</button>}
              {(update.toEveryone || update.sites.length > 0) && <button type="button" className="warn" onClick={() => setOpen({ sheet: "withdraw", update })}>Withdraw</button>}
            </span>
          </li>
        ))}
      </ul>
      {open?.sheet === "some" && (
        <Sheet title={`Send ${open.update.release} to`} onClose={close}>
          <Form className="fields" onSend={async values => {
            const sites = branches(businesses).filter(site => values.isOn(site.siteId)).map(site => site.siteId);
            await ask("OfferUpdate", { release: open.update.release, toEveryone: false, sites });
            await done(`Sent to ${many(sites.length, "branch", "branches")}`);
          }}>
            <div className="choices">
              {branches(businesses).map(site => {
                const isSent = open.update.sites.includes(site.siteId);
                return <Check key={site.siteId} name={site.siteId} defaultChecked={isSent} disabled={isSent}>{site.business}, {site.name}<small className="block">{site.version ? `Has ${site.version}` : "Version unknown"}{isSent && ", already sent"}</small></Check>;
              })}
            </div>
            <div className="buttons"><button type="button" onClick={close}>Cancel</button><SendButton>Send</SendButton></div>
          </Form>
        </Sheet>
      )}
      {open?.sheet === "all" && (
        <ConfirmSheet title={`Send ${open.update.release} to all?`} go="Send to all" onClose={close}
          run={async () => { await ask("OfferUpdate", { release: open.update.release, toEveryone: true, sites: [] }); await done("Sent to all"); }}>
          <p>Every branch is offered this version, {many(branches(businesses).length, "branch", "branches")} now and each new one.</p>
        </ConfirmSheet>
      )}
      {open?.sheet === "withdraw" && (
        <ConfirmSheet title={`Withdraw ${open.update.release}?`} go="Withdraw" onClose={close}
          run={async () => { await ask("WithdrawUpdate", { release: open.update.release }); await done("Withdrawn"); }}>
          <p>No other branch gets this version. A branch that has it already keeps it.</p>
        </ConfirmSheet>
      )}
    </>
  );
}
