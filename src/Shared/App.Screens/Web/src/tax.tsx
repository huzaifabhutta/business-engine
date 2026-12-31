// Invoices that have no number of the tax authority yet. Only loaded for whoever may decide about them.

import type { Page } from "./frame/pages";
import { TaxPage } from "./tax/TaxPage";

export const taxPage: Page = { name: "tax", content: () => <TaxPage /> };
