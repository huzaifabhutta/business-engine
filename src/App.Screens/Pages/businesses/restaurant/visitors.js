// Orders and calls that guests send with their phones. Whoever is signed in sees them, whatever page is open.

import { t } from "../../shared/words.js";
import { data } from "./data.js";

export const visitors = {
  takesOrders: true,

  // Where an order from a phone comes from, as the staff call it.
  placeOf({ attributes }) {
    const table = data.tables.find(one => one.tableId === attributes?.table);
    return table ? t("table", { name: table.name }) : null;
  },
};
