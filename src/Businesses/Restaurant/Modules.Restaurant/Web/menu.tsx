// The menu for an owner: items, categories, modifiers, and a whole menu from a file.

import type { Page } from "@screens/frame/pages";
import { MenuPage } from "./menu/MenuPage";

export const menuPage: Page = { name: "menu", content: ([part]) => <MenuPage part={part} /> };
