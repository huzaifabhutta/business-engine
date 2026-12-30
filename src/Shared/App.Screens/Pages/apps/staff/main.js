// For whoever serves customers with a tablet or phone, without a cash drawer.

import { runApplication, sellingPages } from "../../react/application.js";
import { billsPage } from "../../shared/bills.js";
import { ownPrinter } from "../../shared/printers.js";
import { receiptPage } from "../../shared/receipt.js";

runApplication("staff", ({ site, business, role }) => [...sellingPages(business, site), ...(role === "Operator" ? [] : [billsPage(site)]), receiptPage(business.home, { ownPrinter })]);
