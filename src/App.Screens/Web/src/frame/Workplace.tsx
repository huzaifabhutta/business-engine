import { type ReactNode, useEffect, useState } from "react";
import { type Change, type Listener, Listeners } from "../shared/changes";
import { sayProblem } from "../shared/messages";
import { t } from "../shared/words";
import { Frame } from "./Frame";
import { PageHost } from "./PageHost";
import type { Page } from "./pages";

/** What one person does at one site, until somebody signs out or everything is drawn again. */
export interface Work {
  id: number;
  place: ReactNode;
  person: string | undefined;
  tools: ReactNode;
  alerts: ReactNode;
  leave: (() => void) | null;
  pages: Page[];

  /** Reads what the pages share, before the first one opens. */
  prepare: () => Promise<unknown>;

  /** Reads it again after a change. */
  refresh: (change: Change) => Promise<unknown>;

  /** Hears of changes until the returned function is called. */
  listen: (changed: (change: Change) => void, connected: (isConnected: boolean) => void) => () => void;

  /** Aborted at once when it is over. The frame can stay a little longer, until there is something else to see. */
  over: AbortController;
}

export function Workplace({ work }: { work: Work }) {
  const [listeners] = useState(() => new Set<Listener>());
  const [isReady, setReady] = useState(false);
  const [isConnected, setConnected] = useState(true);
  const [address, setAddress] = useState(location.hash);

  useEffect(() => {
    const { signal } = work.over;
    window.addEventListener("hashchange", () => setAddress(location.hash), { signal });
    const tell = async (change: Change) => {
      try {
        await work.refresh(change);
        await Promise.all([...listeners].map(async listener => { await listener(change); }));
      } catch { /* The next change, or the next connection, reads everything again. */ }
    };
    work.prepare().catch(sayProblem).then(() => {
      if (signal.aborted) return;
      setReady(true);
      signal.addEventListener("abort", work.listen(change => void tell(change), setConnected));
    });
    return () => work.over.abort();
  }, [work, listeners]);

  const [wanted, ...rest] = address.slice(2).split("/");
  const page = work.pages.find(p => p.name === wanted) ?? work.pages[0];
  const args = rest.map(decodeURIComponent);
  return (
    <Listeners value={listeners}>
      <Frame place={work.place} person={work.person} tools={work.tools} leave={work.leave} pages={work.pages} current={page && (page.tabOf?.(args) ?? page.name)}
        alerts={<>{!isConnected && <p className="offline">{t("offline")}</p>}{work.alerts}</>}>
        {isReady && page ? <PageHost key={address} page={page} args={args} isRedrawn={() => work.over.signal.aborted} /> : <main className="page" />}
      </Frame>
    </Listeners>
  );
}
