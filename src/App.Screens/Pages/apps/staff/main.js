// For whoever serves customers with a tablet or phone, without a cash drawer.

import { runApplication } from "../../shared/application.js";
import { billsPage } from "../../shared/bills.js";
import { ownPrinter } from "../../shared/printers.js";
import { receiptPage } from "../../shared/receipt.js";

runApplication("staff", ({ site, business, role }) => [...business.pages, ...(role === "Operator" ? [] : [billsPage(site)]), receiptPage(business.home, { ownPrinter })]);
