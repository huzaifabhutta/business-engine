// The Back Office at a site.

import { runApplication } from "./application";
import { officePages } from "./office/pages";

export const runOffice = (): void => runApplication("office", parts => officePages(parts));
