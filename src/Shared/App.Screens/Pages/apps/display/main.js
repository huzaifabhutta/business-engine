// What has to be prepared. It can hang where nobody signs in.

import { offPage, runApplication } from "../../react/application.js";

runApplication("display", ({ business }) => business.pages.length > 0 ? business.pages : [offPage]);
