// Forms, and what stands in them. The fields keep what was typed themselves, so nothing that arrives meanwhile can change it.

import { type ComponentProps, createContext, type ReactNode, type SubmitEvent, useContext, useId, useRef, useState } from "react";
import { sayProblem } from "./messages";

const Busy = createContext(false);

/** What stood in a form when it was sent. Fields that are switched off are not in it. */
export class Values {
  readonly #data: FormData;

  constructor(data: FormData) { this.#data = data; }

  /** The text of a field without spaces around it. */
  text(name: string): string { return this.exact(name).trim(); }

  /** The text of a field as it was typed, such as a PIN. */
  exact(name: string): string {
    const value = this.#data.get(name);
    return typeof value === "string" ? value : "";
  }

  isOn(name: string): boolean { return this.#data.has(name); }
}

interface FormProps extends Omit<ComponentProps<"form">, "onSubmit" | "action"> {
  /** Runs once, also after a double tap. "button" is the value of the button that sent the form. */
  onSend: (values: Values, button: string) => Promise<unknown>;
  onProblem?: (problem: unknown) => void;
}

export function Form({ onSend, onProblem = sayProblem, children, ...others }: FormProps) {
  const [isBusy, run] = useOnce(onProblem);
  const send = (event: SubmitEvent<HTMLFormElement>) => {
    event.preventDefault();
    const button = event.nativeEvent.submitter;
    const values = new Values(new FormData(event.currentTarget));
    void run(() => onSend(values, button instanceof HTMLButtonElement ? button.value : ""));
  };
  return <form onSubmit={send} {...others}><Busy value={isBusy}>{children}</Busy></form>;
}

/** Sends the form around it. It is off while that takes. */
export function SendButton({ disabled, ...others }: ComponentProps<"button">) {
  return <button className="main" {...others} disabled={useContext(Busy) || disabled} />;
}

interface ActionButtonProps extends Omit<ComponentProps<"button">, "onClick"> {
  run: () => Promise<unknown>;
}

/** Does something that takes a moment. The button is off until it is done, so a double tap cannot do it twice. */
export function ActionButton({ run, disabled, ...others }: ActionButtonProps) {
  const [isBusy, once] = useOnce(sayProblem);
  return <button type="button" {...others} disabled={isBusy || disabled} onClick={() => void once(run)} />;
}

function useOnce(onProblem: (problem: unknown) => void) {
  const [isBusy, setBusy] = useState(false);

  // Two taps can come before the button is drawn again.
  const isRunning = useRef(false);
  const run = async (work: () => Promise<unknown>) => {
    if (isRunning.current) return;
    isRunning.current = true;
    setBusy(true);
    try { await work(); } catch (problem) { onProblem(problem); } finally {
      isRunning.current = false;
      setBusy(false);
    }
  };
  return [isBusy, run] as const;
}

export function Field({ label, hint, children }: { label: ReactNode; hint?: ReactNode; children: ReactNode }) {
  return <label className="field"><span>{label}</span>{children}{hint && <small>{hint}</small>}</label>;
}

interface ChoiceProps {
  name: string;
  label: string;
  chosen: string;
  isFixed?: boolean;
  options: { value: string; words: ReactNode; className?: string }[];
}

/** One of a few, all of which can be seen. */
export function Choice({ name, label, chosen, isFixed, options }: ChoiceProps) {
  const title = useId();
  return (
    <fieldset aria-labelledby={title}>
      <legend id={title}>{label}</legend>
      <div className="segments">
        {options.map(({ value, words, className }) => (
          <label key={value}><input type="radio" name={name} value={value} defaultChecked={value === chosen} disabled={isFixed} /><span className={className || undefined}>{words}</span></label>
        ))}
      </div>
    </fieldset>
  );
}

export function Check({ children, ...input }: ComponentProps<"input">) {
  return <label className="check"><input type="checkbox" {...input} /><span>{children}</span></label>;
}
