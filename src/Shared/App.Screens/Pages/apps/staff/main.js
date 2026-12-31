// For whoever serves customers with a tablet or phone, without a cash drawer.

import { runApplication, sellingPages } from "../../react/application.js";
import { may } from "../../shared/api.js";
import { billsPage } from "../../shared/bills.js";
import { h, show } from "../../shared/dom.js";
import { ownPrinter } from "../../shared/printers.js";
import { receiptPage } from "../../shared/receipt.js";
import { t } from "../../shared/words.js";

// An owner can take away everything that there is to do on this device.
const nothingPage = { name: "nothing", open: page => { show(page, h("p", { class: "empty" }, t("no-application"))); } };

runApplication("staff", ({ site, business }) => !may("orders.take") ? [nothingPage]
  : [...sellingPages(business, site), ...(may("receipts.old") ? [billsPage(site)] : []), receiptPage(business.home, { ownPrinter })]);
