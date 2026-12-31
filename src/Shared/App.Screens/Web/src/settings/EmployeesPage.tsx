// Who works here, and as what. The same page on site and online. PINs are only set on site, so that nobody can open a till from far away.

import { useState } from "react";
import { Avatar } from "../shared/Avatar";
import { useChanges } from "../shared/changes";
import { ask, newId, onSite, person, type Person, type Role, send, type Site } from "../shared/engine";
import { Choice, Field, Form, SendButton } from "../shared/Form";
import { say } from "../shared/messages";
import { Sheet } from "../shared/Sheet";
import { useAnswer } from "../shared/useAnswer";
import { t } from "../shared/words";
import { elsewhereText, isChangedElsewhere } from "./managed";
import { exceptionsOf, hasAll, isShown, type Permission, PermissionSheet, RoleList } from "./Permissions";

const roles: Role[] = ["Assistant", "Preparer", "Operator", "Manager", "Owner", "Technician"];

interface EmployeesProps {
  /** The frame keeps it up to date, so it is read again after each change. */
  site: Site;
  whenChanged: () => unknown;
}

type Open = { what: "new" } | { what: "edit" | "permissions" | "pin" | "remove"; user: Person };

export function EmployeesPage({ site, whenChanged }: EmployeesProps) {
  const [staff, setStaff] = useState(site.staff);
  const [open, setOpen] = useState<Open | null>(null);

  // Changes made here would be refused then, so the buttons are not shown at all.
  const [known, readAgain] = useAnswer(async () => {
    const [profile, permissions] = await Promise.all([ask("ReadSiteProfile"), ask("ReadPermissions")]);
    return { isFixed: isChangedElsewhere(profile), permissions };
  });
  useChanges(async change => {
    if (change !== null && change !== "settings.applied") return;
    setStaff(site.staff);
    await readAgain();
  });
  if (!known) return null;
  const { isFixed, permissions } = known;

  const close = () => setOpen(null);
  const done = async () => {
    close();
    say(t(onSite() ? "saved" : "staff.saved"));
    await whenChanged();
    setStaff(site.staff);
  };
  return (
    <>
      {isFixed
        ? <p className="hint">{elsewhereText()}</p>
        : <div className="actions"><button type="button" className="main" onClick={() => setOpen({ what: "new" })}>{t("staff.new")}</button></div>}
      <section>
        <h1>{t("staff")}</h1>
        <div className="rows">
          {staff.map(user => (
            <div key={user.userId} className="row employee">
              <div className="person"><Avatar name={user.name} /><div><strong><bdi>{user.name}</bdi></strong><small>{t(`role.${user.role}`)}<Exceptions user={user} all={permissions} /></small></div></div>
              <div className="choices">
                {onSite() && <button type="button" aria-label={`${t("staff.new-pin")}: ${user.name}`} onClick={() => setOpen({ what: "pin", user })}>{t("staff.new-pin")}</button>}
                {!isFixed && !hasAll(user) && <button type="button" aria-label={`${t("permissions")}: ${user.name}`} onClick={() => setOpen({ what: "permissions", user })}>{t("permissions")}</button>}
                {!isFixed && <button type="button" aria-label={`${t("edit")}: ${user.name}`} onClick={() => setOpen({ what: "edit", user })}>{t("edit")}</button>}
              </div>
            </div>
          ))}
        </div>
      </section>
      {!onSite() && <p className="hint">{t("staff.pin-at-site")}</p>}
      <RoleList all={permissions} />
      {open?.what === "new" && <EditSheet onClose={close} onDone={done} />}
      {open?.what === "edit" && <EditSheet user={open.user} onClose={close} onDone={done} onRemove={() => setOpen({ what: "remove", user: open.user })} />}
      {open?.what === "permissions" && <PermissionSheet user={open.user} all={permissions} onClose={close} onDone={done} />}
      {open?.what === "pin" && <PinSheet user={open.user} onClose={close} />}
      {open?.what === "remove" && <RemoveSheet user={open.user} onClose={close} onDone={done} />}
    </>
  );
}

function Exceptions({ user, all }: { user: Person; all: Permission[] }) {
  const count = exceptionsOf(user, all.filter(isShown)).length;
  return count > 0 && <> · {t("permissions.exceptions", { count })}</>;
}

interface EditProps {
  user?: Person;
  onClose: () => void;
  onDone: () => Promise<void>;
  onRemove?: () => void;
}

function EditSheet({ user, onClose, onDone, onRemove }: EditProps) {
  // The same ID for each try, so that a second one never adds a second person.
  const [userId] = useState(() => user?.userId ?? newId());
  const needsPin = !user && onSite();
  const isMe = userId === person()?.userId;
  return (
    <Sheet title={user?.name ?? t("staff.new")} onClose={onClose}>
      <Form onSend={async values => {
        const role = roles.find(r => r === values.text("role")) ?? user?.role ?? "Operator";
        await send("SaveStaffMember", { userId, name: values.text("name"), role });

        // If only the PIN is refused, the person is there already. Saving again then only repeats what is the same.
        if (needsPin) await send("SetPin", { userId, pin: values.exact("pin") });
        await onDone();
      }}>
        <Field label={t("name")}><input name="name" required maxLength={40} defaultValue={user?.name} autoComplete="off" dir="auto" /></Field>
        <Choice name="role" label={t("staff.role")} chosen={user?.role ?? "Operator"} isFixed={isMe}
          options={roles.map(role => ({ value: role, words: <>{t(`role.${role}`)}<small>{t(`role.${role}.explain`)}</small></> }))} />
        {needsPin && <PinField label={t("sign-in.pin")} />}
        <SendButton>{t("save")}</SendButton>
      </Form>
      {user && !isMe && <button type="button" className="danger" onClick={onRemove}>{t("staff.remove")}</button>}
    </Sheet>
  );
}

function PinField({ label }: { label: string }) {
  return <Field label={label} hint={t("staff.pin-hint")}><input name="pin" required inputMode="numeric" pattern="[0-9]{4,8}" maxLength={8} autoComplete="off" dir="ltr" /></Field>;
}

function PinSheet({ user, onClose }: { user: Person; onClose: () => void }) {
  return (
    <Sheet title={user.name} onClose={onClose}>
      <Form onSend={async values => {
        await send("SetPin", { userId: user.userId, pin: values.exact("pin") });
        onClose();
        say(t("saved"));
      }}>
        <PinField label={t("staff.new-pin")} />
        <SendButton>{t("save")}</SendButton>
      </Form>
    </Sheet>
  );
}

function RemoveSheet({ user, onClose, onDone }: { user: Person; onClose: () => void; onDone: () => Promise<void> }) {
  return (
    <Sheet title={user.name} onClose={onClose}>
      <Form onSend={async () => {
        await send("RemoveStaffMember", { userId: user.userId });
        await onDone();
      }}>
        <p>{t("staff.remove-sure")}</p>
        <SendButton className="danger">{t("staff.remove")}</SendButton>
      </Form>
    </Sheet>
  );
}
