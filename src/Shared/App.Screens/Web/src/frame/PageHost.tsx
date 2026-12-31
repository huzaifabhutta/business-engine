import { useEffect, useState } from "react";
import { NoConnection } from "../../../Pages/shared/api.js";
import { sayProblem } from "../shared/messages";
import type { Page } from "./pages";

interface PageHostProps {
  page: Page;
  args: string[];
}

/** The place of the open page. */
export function PageHost({ page, args }: PageHostProps) {
  const [found, setFound] = useState(page.load ? null : page);
  useEffect(() => {
    let isWanted = true;
    page.load?.().then(loaded => { if (isWanted) setFound(loaded); }, () => { if (isWanted) sayProblem(new NoConnection()); });
    return () => { isWanted = false; };
  }, [page]);

  const content = found?.content?.(args) ?? null;
  return <main className={`page page-${page.name}`}>{page.around ? page.around(content) : content}</main>;
}
