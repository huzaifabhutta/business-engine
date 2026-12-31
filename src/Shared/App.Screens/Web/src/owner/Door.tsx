// Joining with a link, signing in, and opening a business as support.

import { type ReactNode, useEffect, useRef, useState } from "react";
import { LanguageButton } from "../frame/Frame";
import { Field, Form, SendButton } from "../shared/Form";
import { say } from "../shared/messages";
import { explain } from "../shared/words";
import { begin, send, t } from "./connection";
import { Join } from "./Join";
import { RegisterBusiness } from "./RegisterBusiness";

interface DoorProps { whenReady: () => void }

/** Everything before an owner is signed in. */
export function OwnerDoor({ whenReady }: DoorProps) {
  const [address, setAddress] = useState(location.hash);
  const [, drawAgain] = useState(0);
  useEffect(() => {
    const read = () => setAddress(location.hash);
    window.addEventListener("hashchange", read);
    return () => window.removeEventListener("hashchange", read);
  }, []);

  // A link works only once, so it does not stay in the history of the browser.
  const goToSignIn = () => { history.replaceState(null, "", "#/"); setAddress("#/"); };
  const done: Done = (answer, isVisitor) => {
    begin(answer, isVisitor);
    history.replaceState(null, "", "#/");
    whenReady();
  };
  const [name, ...rest] = address.slice(2).split("/");
  const signInInstead = <button type="button" className="quiet" onClick={goToSignIn}>{t("owner.sign-in")}</button>;
  return (
    <main className="start">
      <div className="start-card">
        {name === "join" ? <Join key={address} link={rest} whenDone={done} whenLost={goToSignIn} instead={signInInstead} />
          : name === "register" ? <RegisterBusiness instead={signInInstead} />
          : name === "support" ? <SupportVisit whenDone={done} instead={signInInstead} /> : <SignIn whenDone={done} />}
        <LanguageButton whenChanged={() => drawAgain(count => count + 1)} />
      </div>
    </main>
  );
}

export type Done = (answer: Parameters<typeof begin>[0], isVisitor?: boolean) => void;

export const NameInput = ({ isFirst = false }: { isFirst?: boolean }) =>
  <input name="name" required maxLength={100} autoComplete="username" autoCapitalize="none" spellCheck={false} dir="ltr" autoFocus={isFirst} />;

export const SecondStepInput = () =>
  <input name="second-step" required inputMode="numeric" pattern="[0-9]{6}" maxLength={6} autoComplete="one-time-code" dir="ltr" />;

function SignIn({ whenDone }: { whenDone: Done }) {
  const [problem, setProblem] = useState("");
  const form = useRef<HTMLFormElement>(null);
  return (
    <>
      <h1>{t("owner.sign-in")}</h1>
      <Form ref={form} onProblem={error => setProblem(explain(error))} onSend={async values => {
        setProblem("");
        const answer = await send("SignInWithPassword", { signInName: values.text("name"), password: values.exact("password"), secondStep: values.exact("second-step") });
        if (answer.isSignedIn) { whenDone(answer); return; }

        // The code has been used, or it is already another one.
        (form.current!.elements.namedItem("second-step") as HTMLInputElement).value = "";
        setProblem(t("owner.wrong"));
      }}>
        <Field label={t("owner.name")}><NameInput isFirst /></Field>
        <Field label={t("owner.password")}><input name="password" type="password" required maxLength={200} autoComplete="current-password" dir="ltr" /></Field>
        <Field label={t("owner.second-step")}><SecondStepInput /></Field>
        <p className="pin-result" role="alert">{problem}</p>
        <SendButton>{t("sign-in.go")}</SendButton>
      </Form>
      <p className="hint">{t("owner.lost")}</p>
      <a className="as-button" href="#/register">{t("register")}</a>
    </>
  );
}

/** Only support knows this address: /#/support */
function SupportVisit({ whenDone, instead }: { whenDone: Done; instead: ReactNode }) {
  return (
    <>
      <h1>{t("support.visit")}</h1>
      <Form onSend={async values => {
        const answer = await send("VisitAsSupport", { key: values.exact("key"), code: values.exact("code"), reason: values.text("reason") });
        if (answer.isSignedIn) whenDone(answer, true); else say(t("failed"), "bad");
      }}>
        <Field label={t("support.key")}><input name="key" type="password" required maxLength={200} autoComplete="off" dir="ltr" /></Field>
        <Field label={t("support.code")}><input name="code" required maxLength={20} autoComplete="off" autoCapitalize="characters" dir="ltr" /></Field>
        <Field label={t("support.reason")} hint={t("support.reason-hint")}><input name="reason" required minLength={5} maxLength={200} autoComplete="off" /></Field>
        <SendButton>{t("sign-in.go")}</SendButton>
      </Form>
      {instead}
    </>
  );
}
