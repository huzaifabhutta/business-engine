import { useEffectEvent, useLayoutEffect, useRef, useState } from "react";
import { showDamage } from "../../../Pages/shared/damage.js";
import type { Refusal, Site } from "../shared/engine";
import { SignIn } from "../sign-in/SignIn";

interface DoorProps {
  /** There is something to see now, so whatever was there before can go. */
  whenShown: () => void;

  /** Someone is signed in, also if that was so before. */
  whenReady: (site: Site) => void;
}

/** Signing in, or what to do if the records are damaged. Both functions have to stay the same ones. */
export function Door({ whenShown, whenReady }: DoorProps) {
  const [damage, setDamage] = useState<Refusal["details"] | null>(null);
  if (damage) return <Damage details={damage} whenShown={whenShown} whenGood={() => setDamage(null)} />;
  return <div className="door"><SignIn whenShown={whenShown} whenReady={whenReady} whenDamaged={refusal => setDamage(refusal.details)} /></div>;
}

/** This page has no React, because it has to work when little else does. */
function Damage({ details, whenShown, whenGood }: { details: Refusal["details"]; whenShown: () => void; whenGood: () => void }) {
  const place = useRef<HTMLDivElement>(null);
  const open = useEffectEvent(() => {
    whenShown();
    return showDamage(place.current!, details, whenGood).close;
  });
  useLayoutEffect(() => open(), []);
  return <div ref={place} className="hosted" />;
}
