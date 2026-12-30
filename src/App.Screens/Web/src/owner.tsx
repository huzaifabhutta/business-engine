// The application of an owner on the internet.

import { createRoot } from "react-dom/client";
import * as api from "../../Pages/shared/api.js";
import { OwnerApplication } from "./frame/OwnerApplication";
import { speak } from "./shared/words";

type OwnerApplicationProps = Parameters<typeof OwnerApplication>[0];

export function runForOwner(parts: OwnerApplicationProps): void {
  speak(api.recall("language") ?? "en");
  createRoot(document.getElementById("app")!).render(<OwnerApplication {...parts} />);
}
