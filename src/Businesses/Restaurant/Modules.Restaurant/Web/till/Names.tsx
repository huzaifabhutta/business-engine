import { currentLanguage } from "@pages/shared/words.js";

const isUrdu = (text: string): boolean => /[\u0600-\u06ff]/.test(text);

/** The name in the other language stands below. Whoever reads Urdu sees the Urdu one first. */
export function Names({ name, second }: { name: string; second: string | null }) {
  if (!second) return <bdi>{name}</bdi>;
  const lang = isUrdu(second) ? "ur" : undefined;
  return (
    <span className="names">
      {currentLanguage() === "ur" ? <><bdi lang={lang} dir="auto">{second}</bdi><bdi className="other-name">{name}</bdi></>
        : <><bdi>{name}</bdi><bdi className="other-name" lang={lang} dir="auto">{second}</bdi></>}
    </span>
  );
}
