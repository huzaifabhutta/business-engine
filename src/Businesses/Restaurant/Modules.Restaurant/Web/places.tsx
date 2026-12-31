// The kitchen stations: where the items of each category are prepared.

import type { Page } from "@screens/frame/pages";
import { PlacesPage } from "./places/PlacesPage";

export const placesPage: Page = { name: "places", content: () => <PlacesPage /> };
