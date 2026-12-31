import { t } from "../connection";

interface StepsProps {
  count: string;
  name: string;

  /** Null when there is nothing less. */
  less: (() => void) | null;
  more: () => void;
}

/** One less, how many, and one more. */
export const Steps = ({ count, name, less, more }: StepsProps) => (
  <div className="hand-steps" dir="ltr">
    <button type="button" aria-label={`${t("less")}: ${name}`} disabled={!less} onClick={less ?? undefined}>−</button>
    <output>{count}</output>
    <button type="button" aria-label={`${t("more")}: ${name}`} onClick={more}>+</button>
  </div>
);
