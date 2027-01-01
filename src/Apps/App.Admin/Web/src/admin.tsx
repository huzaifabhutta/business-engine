// The program of our own team.

import { createRoot } from "react-dom/client";
import { Application } from "./Application";
import { addOurWords } from "./words";

addOurWords();
createRoot(document.getElementById("app")!).render(<Application />);
