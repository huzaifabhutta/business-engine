// The applications at a site. Each one says which pages it has.

import { createRoot } from "react-dom/client";
import * as api from "../../Pages/shared/api.js";
import { findStart } from "../../Pages/shared/applications.js";
import { Application, type Parts } from "./frame/Application";
import { Door } from "./frame/Door";
import type { Business, Page } from "./frame/pages";
import { may, type Site } from "./shared/engine";
import { sayProblem } from "./shared/messages";
import { speak, t } from "./shared/words";

export { cashPage, receiptPage, salesPage } from "./till/pages";

const app = document.getElementById("app")!;

/** Runs one application in this window. */
export function runApplication(name: string, pagesOf: (parts: Parts) => Page[]): void {
  speak(api.recall("language") ?? "en");
  createRoot(app).render(<Application name={name} pagesOf={pagesOf} />);
}

/** A kind of business that has no way of selling of its own uses the shared one. */
export const sellingPages = (business: Business, site: Site): Page[] => business.pages.length > 0 ? business.pages : [
  { name: "sale", title: "sale", load: async () => (await import("./sale")).salePage },
  { name: "pay", tabOf: () => "sale", load: async () => (await import("./sale")).payPage(Boolean(site.isStation) && may("sales.sell"), site.parts?.includes("credit") === true) },
];

/** A display whose part was switched off waits until it is on again. */
export const offPage: Page = { name: "off", content: () => <p className="empty">{t("display.off")}</p> };

/** An owner can take away everything that there is to do on a device. */
export const nothingPage: Page = { name: "nothing", content: () => <p className="empty">{t("no-application")}</p> };

/** The first address that everyone knows. It leads to the application for this device and person. */
export function runEntrance(): void {
  speak(api.recall("language") ?? "en");
  createRoot(app).render(<Door whenShown={() => {}} whenReady={site => void findStart(site).then(address => location.replace(address), sayProblem)} />);
}
