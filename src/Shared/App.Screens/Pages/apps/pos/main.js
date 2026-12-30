// The Point of Sale: orders, payments, receipts and the cash drawer.

import { runApplication, sellingPages } from "../../react/application.js";
import { billsPage } from "../../shared/bills.js";
import { cashPage } from "../../shared/cash.js";
import { ownPrinter } from "../../shared/printers.js";
import { receiptPage } from "../../shared/receipt.js";

runApplication("pos", ({ site, business }) => [...sellingPages(business, site), billsPage(site), cashPage(site, business), receiptPage(business.home, { ownPrinter })]);
