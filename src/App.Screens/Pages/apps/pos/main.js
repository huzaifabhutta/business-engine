// The Point of Sale: orders, payments, receipts and the cash drawer.

import { runApplication } from "../../shared/application.js";
import { billsPage } from "../../shared/bills.js";
import { cashPage } from "../../shared/cash.js";
import { ownPrinter } from "../../shared/printers.js";
import { receiptPage } from "../../shared/receipt.js";

runApplication("pos", ({ site, business }) => [...business.pages, billsPage(site), cashPage(site), receiptPage(business.home, { ownPrinter })]);
