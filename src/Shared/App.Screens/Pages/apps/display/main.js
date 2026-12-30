// What has to be prepared. It can hang where nobody signs in.

import { runApplication } from "../../react/application.js";
import { h, show } from "../../shared/dom.js";
import { t } from "../../shared/words.js";

// It goes on by itself when an owner switches the displays on again.
const offPage = { name: "off", open: page => { show(page, h("p", { class: "empty" }, t("display.off"))); } };

runApplication("display", ({ business }) => business.pages.length > 0 ? business.pages : [offPage]);
