import { ActionButton, Field, Form, SendButton } from "@screens/shared/Form";
import { say } from "@screens/shared/messages";
import { Sheet } from "@screens/shared/Sheet";
import { type ReactNode, useState } from "react";
import { Copy, WhatsApp } from "./Copy";
import { ask, type Business, type Key, type RecoveryKey } from "./service";
import { addMonth, areas, day, dayOf, ways } from "./words";

interface SheetProps { onClose: () => void }

const Cancel = ({ onClose }: SheetProps) => <button type="button" onClick={onClose}>Cancel</button>;

export function ConfirmSheet({ title, children, go, run, onClose }: SheetProps & { title: string; children: ReactNode; go: string; run: () => Promise<unknown> }) {
  return (
    <Sheet title={title} onClose={onClose}>
      <div className="fields">
        {children}
        <div className="buttons"><Cancel onClose={onClose} /><ActionButton className="danger" run={run}>{go}</ActionButton></div>
      </div>
    </Sheet>
  );
}

export function KeySheet({ made, phone, isReplacement, onClose }: SheetProps & { made: Key; phone?: string | null; isReplacement?: boolean }) {
  const until = day(dayOf(made.endsAt));
  const steps = ["Install the program on the main PC of the branch.", "Choose “Use licence key” and type it in.", ...(isReplacement ? ["The records come from the online backup. The old PC stops then."] : [])];
  return (
    <Sheet title="Licence key" onClose={onClose}>
      <div className="fields">
        <p>Works once, on one PC, until {until}. It is shown only now.</p>
        <p className="key" dir="ltr">{made.key}</p>
        <ol>{steps.map(step => <li key={step}>{step}</li>)}</ol>
        <div className="buttons">
          <Copy text={made.key} />
          <WhatsApp phone={phone} text={`Your licence key: ${made.key}\nIt works once, on one PC, until ${until}.\n${steps.map((step, at) => `${at + 1}. ${step}`).join("\n")}`} />
          <button type="button" className="dark" onClick={onClose}>Done</button>
        </div>
      </div>
    </Sheet>
  );
}

export function RecoverySheet({ place, keys: [newest, ...older], onClose }: SheetProps & { place: string; keys: RecoveryKey[] }) {
  return (
    <Sheet title="Recovery key" onClose={onClose}>
      <div className="fields">
        <p>{place}. It opens the backup files of this PC. Give it only to the owner.</p>
        <p className="key long" dir="ltr">{newest!.key}</p>
        {older.length > 0 && (
          <details>
            <summary>Keys of older files</summary>
            <ul className="listing">{older.map(({ key, since }) => <li className="listed" key={key}><b dir="ltr">{key}</b><small>since {day(dayOf(since))}</small></li>)}</ul>
          </details>
        )}
        <p className="soft">It is noted that you looked at it.</p>
        <div className="buttons"><Copy text={newest!.key} /><button type="button" className="dark" onClick={onClose}>Done</button></div>
      </div>
    </Sheet>
  );
}

export function LinkSheet({ title, about, link, phone, onClose }: SheetProps & { title: string; about: string; link: string; phone?: string | null }) {
  const whole = new URL(link, location.origin).href;
  return (
    <Sheet title={title} onClose={onClose}>
      <div className="fields">
        <p>{about}</p>
        <Field label="Link"><input readOnly dir="ltr" value={whole} onFocus={event => event.target.select()} /></Field>
        <div className="buttons"><Copy text={whole} /><WhatsApp phone={phone} text={whole} /><button type="button" className="dark" onClick={onClose}>Done</button></div>
      </div>
    </Sheet>
  );
}

function BranchFields({ first }: { first?: boolean }) {
  return (
    <>
      <div className="two">
        <Field label={first ? "First branch" : "Branch"}><input name="site" required maxLength={60} /></Field>
        <Field label="Branch code for invoices" hint="Such as GUL"><input name="code" required maxLength={10} pattern="[A-Za-z0-9]{1,10}" title="1 to 10 letters or digits" autoCapitalize="characters" /></Field>
      </div>
      <Field label="Address on receipts"><input name="address" required maxLength={200} /></Field>
      <Field label="Sales tax"><select name="area" defaultValue="PRA">{areas.map(([code, name]) => <option key={code} value={code}>{name}</option>)}</select></Field>
    </>
  );
}

export function AddBusinessSheet({ onAdded, onClose }: SheetProps & { onAdded: (key: Key, phone: string) => void }) {
  return (
    <Sheet title="Add business" onClose={onClose}>
      <Form className="fields" onSend={async values => {
        const phone = values.text("phone");
        onAdded(await ask("AddBusiness", {
          businessName: values.text("business"), siteName: values.text("site"), siteCode: values.text("code"), address: values.text("address"), area: values.text("area"),
          ownerName: values.text("owner"), phone, language: values.text("language"),
        }), phone);
      }}>
        <p className="soft">You get its licence key in the next step.</p>
        <Field label="Business name"><input name="business" required maxLength={60} /></Field>
        <div className="two">
          <Field label="Owner"><input name="owner" required maxLength={60} /></Field>
          <Field label="Phone"><input name="phone" type="tel" required maxLength={20} /></Field>
        </div>
        <BranchFields first />
        <Field label="Language of the program"><select name="language"><option value="en">English</option><option value="ur">Urdu</option></select></Field>
        <div className="buttons"><Cancel onClose={onClose} /><SendButton>Add and create key</SendButton></div>
      </Form>
    </Sheet>
  );
}

export function AddBranchSheet({ business, onAdded, onClose }: SheetProps & { business: Business; onAdded: (key: Key) => void }) {
  return (
    <Sheet title="Add branch" onClose={onClose}>
      <Form className="fields" onSend={async values => onAdded(await ask("AddBranch", {
        businessId: business.businessId, siteName: values.text("site"), siteCode: values.text("code"), address: values.text("address"), area: values.text("area"),
      }))}>
        <p className="soft">{business.name}. It is paid until the same day as the other branches.</p>
        <BranchFields />
        <div className="buttons"><Cancel onClose={onClose} /><SendButton>Add and create key</SendButton></div>
      </Form>
    </Sheet>
  );
}

export function ContactSheet({ business, onDone, onClose }: SheetProps & { business: Business; onDone: () => Promise<void> }) {
  return (
    <Sheet title="Whom to call" onClose={onClose}>
      <Form className="fields" onSend={async values => {
        await ask("ChangeContact", { businessId: business.businessId, ownerName: values.text("owner"), phone: values.text("phone") });
        await onDone();
        say("Saved");
      }}>
        <Field label="Owner"><input name="owner" required maxLength={60} defaultValue={business.ownerName ?? ""} /></Field>
        <Field label="Phone"><input name="phone" type="tel" required maxLength={20} defaultValue={business.phone ?? ""} /></Field>
        <div className="buttons"><Cancel onClose={onClose} /><SendButton>Save</SendButton></div>
      </Form>
    </Sheet>
  );
}

export function PaymentSheet({ business, usual, onDone, onClose }: SheetProps & { business: Business; usual?: string; onDone: () => Promise<void> }) {
  const today = dayOf(new Date());

  // Sent twice, it counts once.
  const [paymentId] = useState(() => crypto.randomUUID());
  return (
    <Sheet title="Record payment" onClose={onClose}>
      <Form className="fields" onSend={async values => {
        const paidUntil = values.text("until");
        await ask("RecordPayment", {
          paymentId, businessId: business.businessId, amount: values.text("amount").replaceAll(",", ""), way: values.text("way"), paidOn: values.text("on"), paidUntil, note: values.text("note"),
        });
        await onDone();
        say(`Paid until ${day(paidUntil)}`);
      }}>
        <p className="soft">{business.name}{business.paidUntil && `, ${business.isFree ? "free" : "paid"} until ${day(business.paidUntil)}`}. It counts for all branches.</p>
        <div className="two">
          <Field label="Amount in Rs"><input name="amount" required inputMode="decimal" pattern="-?[0-9,]+(\.[0-9]{1,2})?" title="An amount such as 12,000" maxLength={14} defaultValue={usual} /></Field>
          <Field label="Paid by"><select name="way">{ways.map(([code, name]) => <option key={code} value={code}>{name}</option>)}</select></Field>
          <Field label="Received on"><input name="on" type="date" required max={today} defaultValue={today} /></Field>
          <Field label="Now paid until"><input name="until" type="date" required defaultValue={addMonth(business.paidUntil ?? today)} /></Field>
        </div>
        <Field label="Note"><input name="note" maxLength={200} /></Field>
        <p className="soft">A payment cannot be changed later. Correct a mistake with a new one, with a minus before the amount.</p>
        <div className="buttons"><Cancel onClose={onClose} /><SendButton>Save</SendButton></div>
      </Form>
    </Sheet>
  );
}
