import type { ReactNode, RefObject } from "react";
import { t } from "./words";

interface KeypadProps {
  field: RefObject<HTMLInputElement | null>;
  value: string;
  longest: number;
  onChange: (value: string) => void;

  /** What stands at the end of the lowest row: more digits, or a button. */
  last?: string;
  children?: ReactNode;
}

const digits = ["1", "2", "3", "4", "5", "6", "7", "8", "9"];

/** The number pad for touch screens. Whoever has a keyboard types into the same field. */
export function Keypad({ field, value, longest, onChange, last, children }: KeypadProps) {
  // A key replaces what is selected, as on a keyboard.
  const kept = () => {
    const input = field.current;
    return input && value !== "" && input.selectionStart === 0 && input.selectionEnd === value.length ? "" : value;
  };
  const change = (next: string) => { if (next.length <= longest) onChange(next); };
  const key = (digit: string) => <button key={digit} type="button" onClick={() => change(kept() + digit)}>{digit}</button>;

  // The field keeps the focus, so that Enter still means "go on".
  return (
    <div className="keys" dir="ltr" onMouseDown={event => { if (event.target instanceof HTMLButtonElement && event.target.type === "button") event.preventDefault(); }}>
      {digits.map(key)}
      <button type="button" aria-label={t("remove")} onClick={() => change(kept() === value ? value.slice(0, -1) : "")}>⌫</button>
      {key("0")}{last && key(last)}{children}
    </div>
  );
}
