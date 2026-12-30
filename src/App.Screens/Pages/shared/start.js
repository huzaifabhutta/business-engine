// Opens the door: signing in, or what to do if the records are damaged.

import { showDamage } from "./damage.js";
import { h } from "./dom.js";
import { mountSignIn } from "../react/sign-in.js";

let door = null;

/** Goes on with "whenReady" as soon as someone is signed in, also if that was so before. */
export function start(app, whenReady) {
  door?.close();
  const place = h("div", { class: "door" });
  app.append(place);

  // What was there before stays until there is something else to see.
  const whenShown = () => { for (const other of [...app.children]) if (other !== place) other.remove(); };
  const signIn = mountSignIn(place, {
    whenShown,
    whenReady: site => whenReady(site).finally(signIn.close),
    whenDamaged: ({ details }) => {
      signIn.close();
      place.remove();
      door = showDamage(app, details, () => start(app, whenReady));
    },
  });
  door = signIn;
}
