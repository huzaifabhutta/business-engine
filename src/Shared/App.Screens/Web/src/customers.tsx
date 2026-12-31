// Customers, what they bought and what they owe. Only loaded for whoever opens it.

import { CustomerPage } from "./customers/CustomerPage";
import { CustomersPage } from "./customers/CustomersPage";
import { SlipPage } from "./customers/SlipPage";
import type { Page } from "./frame/pages";
import type { Site } from "./shared/engine";

/** The list, one customer, or the slip of a payment. "canReprint" says whether the application has a page for receipts. */
export const customersPage = (site: Site, canReprint = false): Page => ({
  name: "customers", title: "customers",
  content: ([contactId, what, paymentId]) =>
    contactId && what === "payment" && paymentId ? <SlipPage key={paymentId} contactId={contactId} paymentId={paymentId} />
      : contactId ? <CustomerPage key={contactId} site={site} canReprint={canReprint} contactId={contactId} /> : <CustomersPage site={site} />,
});
