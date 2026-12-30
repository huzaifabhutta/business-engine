// The applications at a site. Each one says which pages it has.

import { createRoot } from "react-dom/client";
import * as api from "../../Pages/shared/api.js";
import { findStart } from "../../Pages/shared/applications.js";
import { Application, type Parts } from "./frame/Application";
import { Door } from "./frame/Door";
import type { Page } from "./frame/pages";
import { sayProblem } from "./shared/messages";
import { speak } from "./shared/words";

export { behindSettings } from "./frame/pages";

const app = document.getElementById("app")!;

/** Runs one application in this window. */
export function runApplication(name: string, pagesOf: (parts: Parts) => Page[]): void {
  speak(api.recall("language") ?? "en");
  createRoot(app).render(<Application name={name} pagesOf={pagesOf} />);
}

/** The first address that everyone knows. It leads to the application for this device and person. */
export function runEntrance(): void {
  speak(api.recall("language") ?? "en");
  createRoot(app).render(<Door whenShown={() => {}} whenReady={site => void findStart(site).then(address => location.replace(address), sayProblem)} />);
}
