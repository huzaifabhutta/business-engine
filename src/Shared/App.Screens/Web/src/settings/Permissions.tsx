// What each role may do, and what an owner gave to one person or took away.

import { type Answer, type Person, send } from "../shared/engine";
import { Check, Form, SendButton } from "../shared/Form";
import { Sheet } from "../shared/Sheet";
import { isKnown, t, type Word } from "../shared/words";

export type Permission = Answer<"ReadPermissions">[number];

const wordOf = (name: string) => `permission.${name}`;

/** What belongs to other kinds of business has no words here, and nobody sees it. */
export const isShown = ({ name }: Permission) => isKnown(wordOf(name));

const nameOf = ({ name }: Permission) => t(wordOf(name) as Word);

/** An owner cannot lock themselves out, and a technician sees nothing of the business. */
export const isFixed = ({ role }: Person) => role === "Owner" || role === "Technician";

const has = (user: Person, { name }: Permission) => user.permissions?.includes(name) === true;

/** What differs from the role of a person. */
export const exceptionsOf = (user: Person, all: Permission[]) =>
  isFixed(user) ? [] : all.filter(permission => permission.roles.includes(user.role) !== has(user, permission));

interface PermissionSheetProps {
  user: Person;
  all: Permission[];
  onClose: () => void;
  onDone: () => Promise<void>;
}

export function PermissionSheet({ user, all, onClose, onDone }: PermissionSheetProps) {
  const role = t(`role.${user.role}`);
  const save = async (names: string[]) => {
    // Whatever is not shown stays as it is.
    const others = all.filter(p => !isShown(p) && has(user, p)).map(p => p.name);
    await send("ChangePermissions", { userId: user.userId, permissions: [...names, ...others] });
    await onDone();
  };
  const shown = all.filter(isShown);
  return (
    <Sheet title={t("permissions.of", { name: user.name })} onClose={onClose}>
      <Form onSend={(values, button) => save(shown.filter(p => button === "role" ? p.roles.includes(user.role) : values.isOn(p.name)).map(p => p.name))}>
        <p className="hint">{t("permissions.explain")}</p>
        <div className="permissions">
          {shown.map(permission => {
            const isOfRole = permission.roles.includes(user.role);
            const isOn = has(user, permission);
            return (
              <Check key={permission.name} name={permission.name} defaultChecked={isOn}>
                {nameOf(permission)}{isOn !== isOfRole && <small>{t(isOn ? "permissions.given" : "permissions.taken", { role })}</small>}
              </Check>
            );
          })}
        </div>
        <SendButton>{t("save")}</SendButton>
        {exceptionsOf(user, shown).length > 0 && <SendButton className="quiet" value="role">{t("permissions.reset", { role })}</SendButton>}
      </Form>
    </Sheet>
  );
}

/** Which role has which permission from the start. */
export function RoleList({ all }: { all: Permission[] }) {
  return (
    <section>
      <h2>{t("permissions.roles")}</h2>
      <div className="rows">
        {all.filter(isShown).map(permission => (
          <div key={permission.name} className="row"><div><strong>{nameOf(permission)}</strong><small>{permission.roles.map(role => t(`role.${role}`)).join(", ")}</small></div></div>
        ))}
      </div>
    </section>
  );
}
