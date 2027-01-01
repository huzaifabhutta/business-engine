import { hush } from "@screens/shared/messages";
import { useCallback, useEffect, useState } from "react";
import { BusinessesPage } from "./BusinessesPage";
import { BusinessPage } from "./BusinessPage";
import { Join, SignIn } from "./Door";
import { ask, onSignedOut, type Person, Refusal } from "./service";
import { TeamPage } from "./TeamPage";
import { UpdatesPage } from "./UpdatesPage";

/** The parts of the address behind the #, such as "business" and its ID. */
const readAddress = (): string[] => location.hash.replace(/^#\/?/, "").split("/").map(decodeURIComponent);

export const goTo = (...parts: string[]): void => { location.hash = `#/${parts.map(encodeURIComponent).join("/")}`; };

type State = "asking" | "out" | "unreachable" | Person;

export function Application() {
  const [address, setAddress] = useState(readAddress);
  const [person, setPerson] = useState<State>("asking");
  const enter = useCallback(async () => {
    try { setPerson(await ask("ReadMe")); } catch (problem) { setPerson(problem instanceof Refusal && problem.code === "staff.signed-out" ? "out" : "unreachable"); }
  }, []);

  useEffect(() => {
    const move = () => { hush(); setAddress(readAddress()); };
    addEventListener("hashchange", move);
    onSignedOut(() => setPerson("out"));
    void enter();
    return () => removeEventListener("hashchange", move);
  }, [enter]);

  const [page = "", id = ""] = address;
  if (page === "join") return <Join key={id} code={id} whenDone={async () => { goTo(); await enter(); }} />;
  if (person === "asking") return null;
  if (person === "out") return <SignIn whenDone={enter} />;
  if (person === "unreachable") {
    return (
      <div className="start">
        <div className="start-card">
          <h1>No connection</h1>
          <p>The admin service does not answer. Check your internet connection.</p>
          <button type="button" className="main" onClick={() => void enter()}>Try again</button>
        </div>
      </div>
    );
  }

  const isAdmin = person.role === "Admin";
  const pages = [["", "Businesses"], ...(isAdmin ? [["updates", "Updates"], ["team", "Team"]] : [])] as [string, string][];
  const current = page === "business" ? "" : page;
  return (
    <div className="admin">
      <nav aria-label="Pages">
        <strong>Admin</strong>
        {pages.map(([name, title]) => <a key={name} href={`#/${name}`} aria-current={name === current ? "page" : undefined}>{title}</a>)}
        <div className="me">
          <b>{person.name}</b><span>{person.role}</span>
          <button type="button" className="quiet" onClick={() => void ask("SignOut").finally(() => setPerson("out"))}>Sign out</button>
        </div>
      </nav>
      <main key={address.join("/")}>
        {page === "business" ? <BusinessPage businessId={id} isAdmin={isAdmin} />
          : page === "updates" && isAdmin ? <UpdatesPage />
          : page === "team" && isAdmin ? <TeamPage />
          : <BusinessesPage isAdmin={isAdmin} />}
      </main>
    </div>
  );
}
