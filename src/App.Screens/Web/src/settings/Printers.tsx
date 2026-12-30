// The printers of the site: which there are, and what comes out where.

import { type ChangeEvent, useRef, useState } from "react";
import { readPrinters } from "../../../Pages/shared/printers.js";
import { useChanges } from "../shared/changes";
import { type Answer, ask, type Command, send } from "../shared/engine";
import { ActionButton, Check, Field, Form, SendButton } from "../shared/Form";
import { say, sayProblem } from "../shared/messages";
import { Sheet } from "../shared/Sheet";
import { useAnswer } from "../shared/useAnswer";
import { t } from "../shared/words";

type Known = Answer<"ReadPrinters">;
type Printer = Known["printers"][number];
type Links = Command<"SavePrinters">;
type Save = (change: (all: Links) => Links) => Promise<void>;

const papers = ["80mm", "58mm"] as const;
const paperName = (paper: string) => t(paper === "58mm" ? "paper.58mm" : "paper.80mm");

// What stands before the name of a printer that the main computer knows, because it has no address.
const local = "local:";
const localName = (address?: string) => address?.startsWith(local) ? address.slice(local.length) : null;

// The other pages remember the newest list, to know where a receipt comes out.
const read = (): Promise<Known> => readPrinters();

/** What gets its work on paper, and which changes say that it is something else now. */
export interface Printing { places: () => string[]; changes: string[] }

export function Printers({ printing }: { printing: Printing }) {
  const [found, readAgain] = useAnswer(async () => {
    const [known, devices, localNames] = await Promise.all([read(), ask("ListDevices"), ask("ListLocalPrinters")]);
    return { known, devices, localNames };
  });
  const [open, setOpen] = useState<{ printer?: Printer } | null>(null);
  useChanges(async change => {
    if (change === null || change.startsWith("device.") || printing.changes.includes(change)) await readAgain();
  });

  // One after the other, because each one changes the whole list.
  const last = useRef(Promise.resolve());
  const save: Save = change => {
    const mine = last.current.then(async () => {
      // Read again, because someone else may have changed another printer meanwhile.
      const { printers, destinations, stations } = await read();
      await send("SavePrinters", change({ printers: printers.map(({ name, address, paper }) => ({ name, address, paper })), destinations, stations }));
      say(t("saved"));
      await readAgain();
    });
    last.current = mine.catch(() => {});
    return mine;
  };
  return (
    <section className="printers">
      <h1>{t("printers")}</h1>
      <p className="hint">{t("printers.explain")}</p>
      <div className="rows">{found?.known.printers.map(printer => <PrinterRow key={printer.name} printer={printer} onEdit={() => setOpen({ printer })} />)}</div>
      <div className="actions"><button type="button" disabled={!found} onClick={() => setOpen({})}>{t("printers.add")}</button></div>
      <div className="fields">{found && found.known.printers.length > 0 && <Destinations known={found.known} places={printing.places()} save={save} />}
        {found && found.known.printers.length > 0 && <Receipts known={found.known} devices={found.devices} save={save} />}</div>
      {open && found && <PrinterSheet printer={open.printer} localNames={found.localNames} save={save} onClose={() => setOpen(null)} />}
    </section>
  );
}

function PrinterRow({ printer, onEdit }: { printer: Printer; onEdit: () => void }) {
  const name = localName(printer.address);
  return (
    <div className="row">
      <div>
        <strong>{printer.name}</strong>
        <small>{name === null ? <bdi dir="ltr">{printer.address}</bdi> : <bdi>{name}</bdi>} · {paperName(printer.paper)}</small>
        {printer.problem && <small className="warning">{t(`printer.${printer.problem}`)}</small>}
      </div>
      <ActionButton run={async () => { await send("PrintTestPage", { printer: printer.name }); say(t("printers.test-sent")); }}>{t("printers.test")}</ActionButton>
      <button type="button" onClick={onEdit}>{t("change")}</button>
    </div>
  );
}

function Destinations({ known, places, save }: { known: Known; places: string[]; save: Save }) {
  const names = [...new Set([...places, ...known.destinations.map(d => d.destination)])];
  return (
    <>
      {names.length > 0 && <h2>{t("printers.work")}</h2>}
      {names.map(name => (
        <PrinterChoice key={name} label={name} known={known} chosen={known.destinations.find(d => d.destination === name)?.printer}
          change={printer => save(all => ({ ...all, destinations: [...all.destinations.filter(d => d.destination !== name), ...(printer ? [{ destination: name, printer }] : [])] }))} />
      ))}
    </>
  );
}

function Receipts({ known, devices, save }: { known: Known; devices: Answer<"ListDevices">; save: Save }) {
  return (
    <>
      <h2>{t("printers.receipts")}</h2>
      <p className="hint">{t("printers.receipts-hint")}</p>
      {devices.filter(d => d.state === "Approved").map(({ deviceId, name }) => {
        const link = known.stations.find(s => s.deviceId === deviceId);
        const change = (next: { printer: string; hasDrawer: boolean } | null) =>
          save(all => ({ ...all, stations: [...all.stations.filter(s => s.deviceId !== deviceId), ...(next ? [{ deviceId, ...next }] : [])] }));
        return (
          <div key={deviceId}>
            <PrinterChoice label={name} known={known} chosen={link?.printer} change={printer => change(printer ? { printer, hasDrawer: link?.hasDrawer ?? false } : null)} />
            {link && <DrawerCheck isOn={link.hasDrawer} change={hasDrawer => change({ printer: link.printer, hasDrawer })} />}
          </div>
        );
      })}
    </>
  );
}

// Shows at once what was chosen. If it cannot be saved, it goes back to what really is.
function useChoice<Value>(saved: Value, change: (next: Value) => Promise<void>): [Value, (next: Value) => void] {
  const [chosen, setChosen] = useState<{ next: Value } | null>(null);
  return [chosen ? chosen.next : saved, next => {
    const mine = { next };
    setChosen(mine);
    change(next).catch(sayProblem).finally(() => setChosen(now => now === mine ? null : now));
  }];
}

function PrinterChoice({ label, known, chosen, change }: { label: string; known: Known; chosen?: string; change: (printer: string | null) => Promise<void> }) {
  const [shown, choose] = useChoice(chosen ?? "", printer => change(printer || null));
  return (
    <Field label={label}>
      <select value={shown} onChange={(event: ChangeEvent<HTMLSelectElement>) => choose(event.target.value)}>
        <option value="">{t("printers.none")}</option>
        {known.printers.map(p => <option key={p.name} value={p.name}>{p.name}</option>)}
      </select>
    </Field>
  );
}

function DrawerCheck({ isOn, change }: { isOn: boolean; change: (isOn: boolean) => Promise<void> }) {
  const [shown, choose] = useChoice(isOn, change);
  return <Check checked={shown} onChange={event => choose(event.target.checked)}>{t("printers.drawer")}</Check>;
}

function PrinterSheet({ printer, localNames, save, onClose }: { printer?: Printer; localNames: string[]; save: Save; onClose: () => void }) {
  const ownName = localName(printer?.address);
  const [connection, setConnection] = useState(ownName ?? "");
  const isInNetwork = connection === "";

  // One that was removed from the computer is still shown, so that nothing changes by itself.
  const names = [...new Set([...localNames, ...(ownName === null ? [] : [ownName])])];
  return (
    <Sheet title={printer?.name ?? t("printers.add")} onClose={onClose}>
      <Form onSend={async (values, button) => {
        const isRemoved = button === "remove";
        const next = { name: values.text("name"), address: isInNetwork ? values.text("address") : local + connection, paper: values.text("paper") };
        const renamed = <Link extends { printer: string }>(links: Link[]) =>
          isRemoved ? links.filter(l => l.printer !== printer?.name) : links.map(l => l.printer === printer?.name ? { ...l, printer: next.name } : l);
        await save(({ printers, destinations, stations }) => ({
          printers: printer ? printers.flatMap(p => p.name !== printer.name ? [p] : isRemoved ? [] : [next]) : [...printers, next],
          destinations: renamed(destinations), stations: renamed(stations),
        }));
        onClose();
      }}>
        <Field label={t("name")} hint={t("printers.name-hint")}><input name="name" required maxLength={40} autoComplete="off" defaultValue={printer?.name} /></Field>
        {names.length > 0 && (
          <Field label={t("printers.connection")}>
            <select value={connection} onChange={event => setConnection(event.target.value)}>
              <option value="">{t("printers.network")}</option>
              <optgroup label={t("printers.at-computer")}>{names.map(name => <option key={name} value={name}>{name}</option>)}</optgroup>
            </select>
          </Field>
        )}
        <div hidden={!isInNetwork}>
          <Field label={t("printers.address")} hint={t("printers.address-hint")}>
            <input name="address" required={isInNetwork} maxLength={60} autoComplete="off" dir="ltr" placeholder="192.168.1.50" defaultValue={ownName === null ? printer?.address : ""} />
          </Field>
        </div>
        <Field label={t("printers.paper")}>
          <select name="paper" defaultValue={printer?.paper ?? papers[0]}>{papers.map(size => <option key={size} value={size}>{paperName(size)}</option>)}</select>
        </Field>
        <div className="actions">
          <SendButton>{t("save")}</SendButton>
          {printer && <SendButton className="danger" value="remove" formNoValidate>{t("remove")}</SendButton>}
        </div>
      </Form>
    </Sheet>
  );
}
