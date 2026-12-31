// For whoever serves customers with a tablet or phone, without a cash drawer.

import { nothingPage, receiptPage, runApplication, salesPage, sellingPages } from "../../react/application.js";
import { may } from "../../shared/api.js";

runApplication("staff", ({ site, business }) => !may("orders.take") ? [nothingPage]
  : [...sellingPages(business, site), ...(may("receipts.old") ? [salesPage(site)] : []), receiptPage(business.home)]);
