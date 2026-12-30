// What has to be prepared. It can hang where nobody signs in.

import { runApplication } from "../../react/application.js";

runApplication("display", ({ business }) => business.pages);
