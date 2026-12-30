// From English to Urdu, and back.

import { keep } from "./api.js";
import { h } from "./dom.js";
import { currentLanguage, speak, t } from "./words.js";

/** The device remembers it. */
export function changeLanguage() {
  speak(currentLanguage() === "ur" ? "en" : "ur");
  keep("language", currentLanguage());
}

export const languageButton = after => h("button", { type: "button", class: "quiet language", onclick: () => { changeLanguage(); after(); } }, t("language"));
