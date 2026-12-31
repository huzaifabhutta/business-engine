// The Point of Sale: orders, payments, receipts and the cash drawer.

import { cashPage, receiptPage, runApplication, salesPage, sellingPages } from "../../react/application.js";

runApplication("pos", ({ site, business }) => [...sellingPages(business, site), salesPage(site), cashPage(business),
  ...(site.parts.includes("credit") ? [{ name: "customers", title: "customers", needs: "sales.sell", load: () => import("../../react/customers.js").then(file => file.customersPage(site, true)) }] : []),
  receiptPage(business.home)]);
