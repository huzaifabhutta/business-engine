import { t } from "./words";

interface StepperProps {
  count: number | string;
  less: () => void;
  more: () => void;
}

/** One less, how many, and one more. */
export const Stepper = ({ count, less, more }: StepperProps) => (
  <div className="stepper" dir="ltr">
    <button type="button" aria-label={t("less")} onClick={less}>−</button>
    <output className="amount">{count}</output>
    <button type="button" aria-label={t("more")} onClick={more}>+</button>
  </div>
);
