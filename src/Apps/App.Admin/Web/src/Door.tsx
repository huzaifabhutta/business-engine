import { Field, Form, SendButton } from "@screens/shared/Form";
import { explain } from "@screens/shared/words";
import { useEffect, useState } from "react";
import { ask } from "./service";

type Done = () => Promise<void>;

const CodeInput = () => <input name="code" className="pin" required inputMode="numeric" pattern="[0-9]{6}" maxLength={6} autoComplete="one-time-code" title="6 digits" />;

export function SignIn({ whenDone }: { whenDone: Done }) {
  return (
    <div className="start">
      <div className="start-card">
        <h1>Admin</h1>
        <Form onSend={async values => {
          await ask("SignIn", { name: values.text("name"), password: values.exact("password"), secondStep: values.exact("code") });
          await whenDone();
        }}>
          <Field label="Name"><input name="name" required maxLength={60} autoComplete="username" autoCapitalize="none" autoFocus /></Field>
          <Field label="Password"><input name="password" type="password" required maxLength={200} autoComplete="current-password" /></Field>
          <Field label="Code from your authenticator app"><CodeInput /></Field>
          <SendButton>Sign in</SendButton>
        </Form>
      </div>
    </div>
  );
}

/** Somebody opens the link that an admin sent them. */
export function Join({ code, whenDone }: { code: string; whenDone: Done }) {
  const [invitation, setInvitation] = useState<{ name: string; signInName: string; secret: string } | null>(null);
  const [problem, setProblem] = useState<unknown>(null);
  useEffect(() => {
    let isWanted = true;
    ask("ReadInvitation", { code }).then(found => { if (isWanted) setInvitation(found); }, error => { if (isWanted) setProblem(error); });
    return () => { isWanted = false; };
  }, [code]);
  if (problem) return <div className="start"><div className="start-card"><h1>{explain(problem)}</h1><a href="#/">Sign in</a></div></div>;
  if (!invitation) return null;

  const { name, signInName, secret } = invitation;
  return (
    <div className="start">
      <div className="start-card">
        <h1>Welcome, {name}</h1>
        <p>You sign in as <b>{signInName}</b>.</p>
        <Form onSend={async values => {
          await ask("Join", { code, password: values.exact("password"), secondStep: values.exact("code") });
          await whenDone();
        }}>
          <input type="hidden" name="username" value={signInName} autoComplete="username" />
          <Field label="New password" hint="At least 10 characters"><input name="password" type="password" required minLength={10} maxLength={200} autoComplete="new-password" /></Field>
          <div className="fields">
            <p>Add this account to an authenticator app, such as Google Authenticator.</p>
            <a className="as-button" href={`otpauth://totp/${encodeURIComponent(`Admin: ${signInName}`)}?secret=${secret}&issuer=Admin`}>Open the app on this phone</a>
            <p className="hint">Or type this key into the app:</p>
            <p className="secret">{secret.match(/.{1,4}/g)?.join(" ")}</p>
          </div>
          <Field label="The 6 digits that the app shows"><CodeInput /></Field>
          <SendButton>Join</SendButton>
        </Form>
      </div>
    </div>
  );
}
