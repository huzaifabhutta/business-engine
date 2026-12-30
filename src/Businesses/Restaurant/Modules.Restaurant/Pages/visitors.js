// Orders and calls that guests send with their phones. Whoever is signed in sees them, whatever page is open.

import { placeName } from "./data.js";

export const visitors = {
  takesOrders: true,

  // Where an order from a phone comes from, as the staff call it.
  placeOf: ({ attributes }) => placeName(attributes),
};
