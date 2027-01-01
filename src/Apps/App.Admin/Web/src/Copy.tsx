import { ActionButton } from "@screens/shared/Form";
import { say } from "@screens/shared/messages";

export function Copy({ text }: { text: string }) {
  return <ActionButton run={async () => {
    // Without an encrypted address, a browser does not let a page copy.
    try { await navigator.clipboard.writeText(text); say("Copied"); } catch { say("Select the text and copy it yourself.", "bad"); }
  }}>Copy</ActionButton>;
}

/** Opens WhatsApp with a text for somebody. A number of Pakistan can begin with 0. */
export function WhatsApp({ phone, text }: { phone?: string | null; text: string }) {
  const digits = (phone ?? "").replace(/\D/g, "").replace(/^00/, "").replace(/^0/, "92");
  return <a className="as-button" target="_blank" rel="noreferrer" href={`https://wa.me/${digits}?text=${encodeURIComponent(text)}`}>Send on WhatsApp</a>;
}
