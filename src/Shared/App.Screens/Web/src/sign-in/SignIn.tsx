// From an unknown device to a person who is signed in.

import { type ReactNode, useCallback, useEffect, useLayoutEffect, useRef, useState } from "react";
import { EnvironmentBar, EnvironmentSwitch } from "../frame/EnvironmentBar";
import { codeOf, damaged, deviceId, findSite, introduce, otherDatabase, type Person, person, readSite, type Refusal, signIn, type Site } from "../shared/engine";
import { Field, Form, SendButton } from "../shared/Form";
import { Keypad } from "../shared/Keypad";
import { shortCode } from "../shared/text";
import { changeLanguage, explain, t, takeWordsOf } from "../shared/words";

export interface SignInProps {
  /** There is something to see now. */
  whenShown: () => void;
  whenReady: (site: Site) => void;

  /** The records cannot be read. A plain page takes over. */
  whenDamaged: (refusal: Refusal) => void;
}

type State =
  | { at: "beginning" }
  | { at: "problem"; text: string; lookAgainAfter: number }
  | { at: "introduction" }
  | { at: "approval" }
  | { at: "people"; site: Site }
  | { at: "pin"; site: Site; user: Person };

export function SignIn({ whenShown, whenReady, whenDamaged }: SignInProps) {
  const [state, setState] = useState<State>({ at: "beginning" });
  const newest = useRef(0);

  const look = useCallback(async () => {
    const mine = ++newest.current;
    const next = await findOut(whenReady, whenDamaged);
    if (next && mine === newest.current) setState(next);
  }, [whenReady, whenDamaged]);

  useEffect(() => {
    void look();
    return () => { newest.current = -1; };
  }, [look]);

  const isShown = state.at !== "beginning";
  useLayoutEffect(() => { if (isShown) whenShown(); }, [isShown, whenShown]);

  // Each state is a new one, also if it says the same, so the time begins again.
  useEffect(() => {
    const after = state.at === "problem" ? state.lookAgainAfter : state.at === "approval" ? 2000 : null;
    if (after === null) return;
    const timer = setTimeout(look, after);
    return () => clearTimeout(timer);
  }, [state, look]);

  const speak = () => { changeLanguage(); void look(); };
  switch (state.at) {
    case "beginning": return null;
    case "problem": return <Card onLanguage={speak}><h1>{state.text}</h1></Card>;
    case "introduction": return <Card onLanguage={speak}><Introduction whenAsked={look} /></Card>;
    case "approval": return (
      <Card onLanguage={speak}>
        <h1>{t("connect.waiting")}</h1><p>{t("connect.waiting-explain")}</p><p className="device-code">{shortCode(deviceId())}</p>
      </Card>
    );
    case "people": return (
      <Card isWide onLanguage={speak}><People site={state.site} onChoose={user => setState({ at: "pin", site: state.site, user })} whenOthers={site => setState({ at: "people", site })} whenLost={look} /></Card>
    );
    case "pin": return (
      <Card onLanguage={speak}><Pin user={state.user} whenSignedIn={() => whenReady(state.site)} onBack={() => setState({ at: "people", site: state.site })} /></Card>
    );
  }
}

// What this device may do at present. Null means that someone else goes on from here.
async function findOut(whenReady: SignInProps["whenReady"], whenDamaged: SignInProps["whenDamaged"]): Promise<State | null> {
  try {
    if (!await findSite()) return { at: "problem", text: t("connect.no-site"), lookAgainAfter: 5000 };
    const site = await readSite();
    takeWordsOf(site);
    document.title = site.businessName;
    if (!site.isDisplay && !person()?.code) return { at: "people", site };
    whenReady(site);
    return null;
  } catch (problem) {
    switch (codeOf(problem)) {
      case null: return { at: "problem", text: t("offline"), lookAgainAfter: 3000 };
      case "device.not-recognised": return { at: "introduction" };
      case "device.not-approved": return { at: "approval" };
      case "device.blocked": return { at: "problem", text: t("connect.blocked"), lookAgainAfter: 30000 };
      case damaged: whenDamaged(problem as Refusal); return null;
      default: return { at: "problem", text: explain(problem), lookAgainAfter: 3000 };
    }
  }
}

function Card({ isWide, onLanguage, children }: { isWide?: boolean; onLanguage: () => void; children: ReactNode }) {
  return (
    <main className="start">
      <div className={isWide ? "start-card wide" : "start-card"}>
        <EnvironmentBar />
        <EnvironmentSwitch />
        {children}
        <button type="button" className="quiet language" onClick={onLanguage}>{t("language")}</button>
      </div>
    </main>
  );
}

function Introduction({ whenAsked }: { whenAsked: () => Promise<void> }) {
  return (
    <>
      <h1>{t("connect.title")}</h1>
      <p>{t("connect.explain")}</p>
      <Form onSend={async values => { await introduce(values.text("name")); await whenAsked(); }}>
        <Field label={t("connect.name")}><input name="name" required maxLength={40} placeholder={t("connect.example")} autoComplete="off" autoFocus /></Field>
        <SendButton>{t("connect.ask")}</SendButton>
      </Form>
    </>
  );
}

interface PeopleProps {
  site: Site;
  onChoose: (user: Person) => void;
  whenOthers: (site: Site) => void;
  whenLost: () => void;
}

function People({ site, onChoose, whenOthers, whenLost }: PeopleProps) {
  // Someone who was added a moment ago finds their name here, and someone who was removed is gone.
  useEffect(() => {
    let isOpen = true;
    let timer = setTimeout(look, 3000);
    async function look() {
      try {
        const other = otherDatabase();
        await findSite();
        const now = await readSite();
        if (!isOpen) return;
        if (otherDatabase() !== other || JSON.stringify(now.staff) !== JSON.stringify(site.staff)) whenOthers(now);
        else timer = setTimeout(look, 3000);
      } catch {
        if (isOpen) whenLost();
      }
    }
    return () => { isOpen = false; clearTimeout(timer); };
  }, [site, whenOthers, whenLost]);
  return (
    <>
      <p className="place">{site.businessName}, {site.siteName}</p>
      <h1>{t("sign-in.who")}</h1>
      <div className="people">
        {/* A technician has nothing to do here, only in the control panel of the main computer. */}
        {site.staff.filter(user => user.role !== "Technician").map(user => <button key={user.userId} type="button" onClick={() => onChoose(user)}><strong>{user.name}</strong><small>{t(`role.${user.role}`)}</small></button>)}
      </div>
    </>
  );
}

const Longest = 8;

function Pin({ user, whenSignedIn, onBack }: { user: Person; whenSignedIn: () => void; onBack: () => void }) {
  const [pin, setPin] = useState("");
  const [result, setResult] = useState("");
  const field = useRef<HTMLInputElement>(null);
  const tryIt = async () => {
    setResult("");
    const answer = await signIn(user, pin);
    setPin("");
    if (answer.status === "SignedIn") return whenSignedIn();
    const time = answer.until === null ? "" : new Date(answer.until).toLocaleTimeString("en-PK", { hour: "numeric", minute: "2-digit" });
    setResult(answer.status === "Locked" ? t("sign-in.locked", { time }) : t("sign-in.wrong"));
    field.current?.focus();
  };
  return (
    <>
      <div className="start-person"><h1>{user.name}</h1></div>
      <Form onSend={tryIt} onProblem={problem => { setPin(""); setResult(explain(problem)); }}>
        <input ref={field} type="password" className="pin" inputMode="none" autoComplete="off" maxLength={Longest} aria-label={t("sign-in.pin")} autoFocus value={pin} onChange={event => setPin(event.target.value)} />
        <p className="pin-result" role="alert">{result}</p>
        <Keypad field={field} value={pin} longest={Longest} onChange={setPin}><SendButton>✓</SendButton></Keypad>
      </Form>
      <button type="button" className="quiet" onClick={onBack}>{t("sign-in.back")}</button>
    </>
  );
}
