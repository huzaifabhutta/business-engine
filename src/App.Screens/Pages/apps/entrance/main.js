// The first address that everyone knows. It leads to the application for this device and person.

import { recall } from "../../shared/api.js";
import { findStart } from "../../shared/applications.js";
import { say } from "../../shared/dom.js";
import { start } from "../../shared/start.js";
import { explain, speak } from "../../shared/words.js";

speak(recall("language") ?? "en");
start(document.getElementById("app"), site => findStart(site).then(address => location.replace(address), problem => say(explain(problem), "bad")));
