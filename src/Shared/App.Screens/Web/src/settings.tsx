// The pages that the frame opens. Each one has a name for its address, a title for the navigation, and the permission that it needs.

import type { ReactNode } from "react";
import type { Page, PartGuide } from "./frame/pages";
import { DevicesPage } from "./settings/DevicesPage";
import type { Printing } from "./settings/Printers";
import { EmployeesPage } from "./settings/EmployeesPage";
import { ModulesPage } from "./settings/ModulesPage";
import { ProfilePage } from "./settings/ProfilePage";
import type { Site } from "./shared/engine";
import type { Word } from "./shared/words";

const page = (name: string, title: Word, needs: string, content: () => ReactNode): Page => ({ name, title, needs, content });

export const profilePage = (whenChanged: () => void): Page => page("profile", "profile", "settings.change", () => <ProfilePage whenChanged={whenChanged} />);

/** "isOnSite" adds the PINs. "whenChanged" reads the new list. */
export const employeesPage = (site: Site, { isOnSite, whenChanged }: { isOnSite: boolean; whenChanged: () => unknown }): Page =>
  page("staff", "staff", "settings.change", () => <EmployeesPage site={site} isOnSite={isOnSite} whenChanged={whenChanged} />);

/** "guide" is what the kind of business says about its parts. */
export const modulesPage = (guide: PartGuide): Page => page("modules", "modules", "settings.change", () => <ModulesPage guide={guide} />);

export const devicesPage = (printing: Printing): Page => page("settings", "settings", "devices.manage", () => <DevicesPage printing={printing} />);
