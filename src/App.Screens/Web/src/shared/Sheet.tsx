import { type ReactNode, useEffect, useId, useRef } from "react";
import { createPortal } from "react-dom";

interface SheetProps {
  title: ReactNode;
  isWide?: boolean;
  onClose: () => void;
  children: ReactNode;
}

/** A sheet over the page, for as long as it is part of it. Escape and a tap next to it close it. */
export function Sheet({ title, isWide, onClose, children }: SheetProps) {
  const heading = useId();
  const sheet = useRef<HTMLDialogElement>(null);
  useEffect(() => {
    const dialog = sheet.current;
    if (dialog && !dialog.open) dialog.showModal();
  }, []);
  return createPortal(
    <dialog ref={sheet} className={isWide ? "sheet wide" : "sheet"} aria-labelledby={heading} onClose={onClose}
      onClick={event => { if (event.target === event.currentTarget) onClose(); }}>
      <div className="sheet-head">
        <h2 id={heading}>{title}</h2>
        <button className="quiet round" type="button" aria-label="✕" onClick={onClose}>✕</button>
      </div>
      <div className="sheet-body">{children}</div>
    </dialog>, document.body);
}
