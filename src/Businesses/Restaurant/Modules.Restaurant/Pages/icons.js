// The drawings of a restaurant.

import { addIcons } from "../../shared/icons.js";

const Pot = "M5 10h14v7a3 3 0 0 1-3 3H8a3 3 0 0 1-3-3zM2.5 12.5H5M19 12.5h2.5M9 7c0-1.5 1.2-1.5 1.2-3M13.8 7c0-1.5 1.2-1.5 1.2-3";

addIcons({
  tables: "M4 9h16M6 9v10M18 9v10M9 5h6v4H9z",
  others: "M5 8h14l-1 12H6zM9 8V6a3 3 0 0 1 6 0v2",
  join: "M3 8h8v8H3zM13 8h8v8h-8zM11 12h2",
  held: "M3 6h18v12H3zM12 9.5a2.5 2.5 0 1 0 0 5 2.5 2.5 0 0 0 0-5zM6 12h.01M18 12h.01",
  new: "M6 3h12v18H6zM12 8.5v7M8.5 12h7",
  kitchen: Pot,
  places: Pot,
  menu: "M12 6c-2-1.5-5-2-8-1.5v14c3-.5 6 0 8 1.5 2-1.5 5-2 8-1.5v-14c-3-.5-6 0-8 1.5zM12 6v14",
  plan: "M4 4h7v7H4zM15 4h5v7h-5zM4 15h7v5H4zM15 15h5v5h-5z",
});
