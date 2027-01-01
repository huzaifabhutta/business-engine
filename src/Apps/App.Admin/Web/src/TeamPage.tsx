import { ActionButton, Choice, Field, Form, SendButton } from "@screens/shared/Form";
import { Sheet } from "@screens/shared/Sheet";
import { useAnswer } from "@screens/shared/useAnswer";
import { useState } from "react";
import { ask, type Member, type Role } from "./service";
import { ConfirmSheet, LinkSheet } from "./sheets";
import { actionText, moment } from "./words";

type Open = { sheet: "add" } | { sheet: "remove"; member: Member } | { sheet: "link"; name: string; link: string };

const atFirst = 20;

export function TeamPage() {
  const [team, readTeam] = useAnswer(() => ask("ListTeam"));
  const [actions, readActions] = useAnswer(() => ask("ListActions"));
  const [open, setOpen] = useState<Open | null>(null);
  const [hasAll, setAll] = useState(false);
  if (!team || !actions) return null;

  const close = () => setOpen(null);
  const readAgain = () => Promise.all([readTeam(), readActions()]);
  const showLink = async (name: string, link: string) => { setOpen({ sheet: "link", name, link }); await readAgain(); };
  return (
    <>
      <div className="top">
        <div><h1>Team</h1><p>Support sees the state of every PC and replaces one. Only an admin changes payments and licences.</p></div>
        <button type="button" className="main" onClick={() => setOpen({ sheet: "add" })}>Add person</button>
      </div>
      <ul className="listing">
        {team.map(member => (
          <li className="listed" key={member.memberId}>
            <span><b>{member.name}</b><small>{member.role}, signs in as {member.signInName}{!member.hasJoined && ", has not joined yet"}</small></span>
            <span className="buttons">
              <ActionButton run={async () => showLink(member.name, (await ask("InviteMember", { memberId: member.memberId })).link)}>{member.hasJoined ? "New password" : "Invite again"}</ActionButton>
              <button type="button" className="warn" onClick={() => setOpen({ sheet: "remove", member })}>Remove</button>
            </span>
          </li>
        ))}
      </ul>

      <h3>What was done</h3>
      <ul className="listing">
        {(hasAll ? actions : actions.slice(0, atFirst)).map((action, at) => (
          <li className="listed" key={actions.length - at}><span><b>{actionText(action)}</b><small>{action.who}</small></span><small>{moment(action.doneAt)}</small></li>
        ))}
      </ul>
      {!hasAll && actions.length > atFirst && <button type="button" className="quiet" onClick={() => setAll(true)}>Show more</button>}

      {open?.sheet === "add" && (
        <Sheet title="Add person" onClose={close}>
          <Form className="fields" onSend={async values => {
            const name = values.text("name");
            await showLink(name, (await ask("AddMember", { name, signInName: values.text("sign-in"), role: values.text("role") as Role })).link);
          }}>
            <div className="two">
              <Field label="Name"><input name="name" required maxLength={60} /></Field>
              <Field label="Signs in as"><input name="sign-in" required maxLength={60} autoCapitalize="none" autoComplete="off" /></Field>
            </div>
            <Choice name="role" label="Role" chosen="Support" options={[{ value: "Support", words: "Support" }, { value: "Admin", words: "Admin" }]} />
            <div className="buttons"><button type="button" onClick={close}>Cancel</button><SendButton>Add</SendButton></div>
          </Form>
        </Sheet>
      )}
      {open?.sheet === "link" && <LinkSheet title={`Link for ${open.name}`} about="Send it only to this person. It works once, and they choose their password with it." link={open.link} onClose={close} />}
      {open?.sheet === "remove" && (
        <ConfirmSheet title={`Remove ${open.member.name}?`} go="Remove" onClose={close}
          run={async () => { await ask("RemoveMember", { memberId: open.member.memberId }); close(); await readAgain(); }}>
          <p>They are signed out now and cannot sign in again. What they did stays in the list.</p>
        </ConfirmSheet>
      )}
    </>
  );
}
