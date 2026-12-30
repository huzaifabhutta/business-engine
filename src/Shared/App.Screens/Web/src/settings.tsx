// The pages that the frame opens. Each one has a name for its address, a title for the navigation, and the roles that may open it.

import type { ReactNode } from "react";
import type { Page, PartGuide } from "./frame/pages";
import { DevicesPage } from "./settings/DevicesPage";
import type { Printing } from "./settings/Printers";
import { EmployeesPage } from "./settings/EmployeesPage";
import { ModulesPage } from "./settings/ModulesPage";
import { ProfilePage } from "./settings/ProfilePage";
import type { Role, Site } from "./shared/engine";
import type { Word } from "./shared/words";

const page = (name: string, title: Word, roles: Role[], content: () => ReactNode): Page => ({ name, title, roles, content });

export const profilePage = (whenChanged: () => void): Page => page("profile", "profile", ["Owner"], () => <ProfilePage whenChanged={whenChanged} />);

/** "isOnSite" adds the PINs. "whenChanged" reads the new list. */
export const employeesPage = (site: Site, { isOnSite, whenChanged }: { isOnSite: boolean; whenChanged: () => unknown }): Page =>
  page("staff", "staff", ["Owner"], () => <EmployeesPage site={site} isOnSite={isOnSite} whenChanged={whenChanged} />);

/** "guide" is what the kind of business says about its parts. */
export const modulesPage = (guide: PartGuide): Page => page("modules", "modules", ["Owner"], () => <ModulesPage guide={guide} />);

export const devicesPage = (printing: Printing): Page => page("settings", "settings", ["Manager", "Owner"], () => <DevicesPage printing={printing} />);
