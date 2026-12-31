import { onSite } from "../shared/engine";
import { t } from "../shared/words";

/** Whether this place may not change the settings. A business manages them either online for all its sites, or at the site itself. */
export const isChangedElsewhere = ({ isManagedOnline }: { isManagedOnline?: boolean }): boolean => (isManagedOnline === true) === onSite();

export const elsewhereText = (): string => t(onSite() ? "refused:settings.managed-in-cloud" : "refused:settings.managed-at-site");
