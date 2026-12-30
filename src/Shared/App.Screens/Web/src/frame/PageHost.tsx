import { useEffect, useLayoutEffect, useRef, useState } from "react";
import { NoConnection } from "../../../Pages/shared/api.js";
import { useChanges } from "../shared/changes";
import { sayProblem } from "../shared/messages";
import type { OpenPage, Page } from "./pages";

interface PageHostProps {
  page: Page;
  args: string[];

  /** Whether everything is drawn again, so that nobody leaves the page. */
  isRedrawn: () => boolean;
}

/** The place of the open page. */
export function PageHost({ page, args, isRedrawn }: PageHostProps) {
  const [found, setFound] = useState(page.load ? null : page);
  useEffect(() => {
    let isWanted = true;
    page.load?.().then(loaded => { if (isWanted) setFound(loaded); }, () => { if (isWanted) sayProblem(new NoConnection()); });
    return () => { isWanted = false; };
  }, [page]);

  const name = `page page-${page.name}`;
  if (found?.open) return <PlainPage name={name} open={found.open} args={args} isRedrawn={isRedrawn} />;
  const content = found?.content?.(args) ?? null;
  return <main className={name}>{page.around ? page.around(content) : content}</main>;
}

interface PlainPageProps extends Omit<PageHostProps, "page"> {
  name: string;
  open: NonNullable<Page["open"]>;
}

/** What is inside belongs to the page alone. */
function PlainPage({ name, open, args, isRedrawn }: PlainPageProps) {
  const place = useRef<HTMLElement>(null);
  const opened = useRef<OpenPage | null>(null);

  // Another address is another place, so this runs once.
  useLayoutEffect(() => {
    try { opened.current = open(place.current!, args) ?? null; } catch (problem) { sayProblem(problem); }
    return () => {
      opened.current?.close?.(isRedrawn());
      opened.current = null;
    };
  }, []);
  useChanges(change => opened.current?.update?.(change));
  return <main ref={place} className={name} />;
}
