import { useEffect, useState } from "react";
import { NoConnection } from "../../../Pages/shared/api.js";
import { hush, sayProblem } from "../shared/messages";
import type { Page } from "./pages";

interface PageHostProps {
  page: Page;
  args: string[];
}

const TryAgainAfter = 1500;

/** The place of the open page. Without a connection, its file is asked for until it comes, because nobody could do anything else here. */
export function PageHost({ page, args }: PageHostProps) {
  const [found, setFound] = useState(page.load ? null : page);
  useEffect(() => {
    let isWanted = true;
    let timer: number | undefined;
    let isMissing = false;
    const read = () => page.load?.().then(loaded => {
      if (!isWanted) return;
      if (isMissing) hush();
      setFound(loaded);
    }, () => {
      if (!isWanted) return;
      if (!isMissing) sayProblem(new NoConnection());
      isMissing = true;
      timer = window.setTimeout(read, TryAgainAfter);
    });
    void read();
    return () => { isWanted = false; clearTimeout(timer); };
  }, [page]);

  const content = found?.content?.(args) ?? null;
  return <main className={`page page-${page.name}`}>{page.around ? page.around(content) : content}</main>;
}
