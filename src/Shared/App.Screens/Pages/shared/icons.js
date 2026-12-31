// Our own drawings, made of lines so that they are sharp in every size. Words always stand beside them or in their label.

import { svg } from "./dom.js";

const drawings = {
  pos: "M4 4h16v7H4zM4 11l-1 9h18l-1-9M8 15h8",
  display: "M3 5h18v11H3zM9 20h6M12 16v4",
  office: "M4 20V10M10 20V4M16 20v-8M21 20H3",
  applications: "M4 4h6v6H4zM14 4h6v6h-6zM4 14h6v6H4zM14 14h6v6h-6z",
  sale: "M3 4h3l2.5 11h10L21 8H7M10 19.5h.01M17 19.5h.01",
  bills: "M6 3h12v18l-3-2-3 2-3-2-3 2zM9 8h6M9 12h6",
  cash: "M3 6h18v12H3zM12 9.5a2.5 2.5 0 1 0 0 5 2.5 2.5 0 0 0 0-5zM6 12h.01M18 12h.01",
  dashboard: "M4 4h7v9H4zM14 4h6v5h-6zM14 12h6v8h-6zM4 16h7v4H4z",
  customers: "M12 4a4 4 0 1 0 0 8 4 4 0 0 0 0-8zM5 20c0-3.5 3-6 7-6s7 2.5 7 6",
  activity: "M5 6h2M5 12h2M5 18h2M10 6h9M10 12h9M10 18h6",
  reports: "M4 20h16M7 16v-5M12 16V5M17 16V9",
  findings: "M4 17l5-5 4 3 7-8M15 7h5v5",
  settings: "M4 7h9M17 7h3M4 17h3M11 17h9M15 5a2 2 0 1 0 0 4 2 2 0 0 0 0-4zM9 15a2 2 0 1 0 0 4 2 2 0 0 0 0-4z",
  night: "M4 6h16v14H4zM4 10h16M8 3v4M16 3v4",
  alerts: "M12 4a5 5 0 0 0-5 5c0 5-2 6-2 7h14c0-1-2-2-2-7a5 5 0 0 0-5-5zM10 19.5h4",
  branches: "M4 10l1.5-5h13L20 10M5 10v10h14V10M4 10h16M10 20v-5h4v5",
  money: "M4 7h14a2 2 0 0 1 2 2v9a2 2 0 0 1-2 2H6a2 2 0 0 1-2-2zM4 7l11-3v3M16 13.5h.01",
  staff: "M9 5a3 3 0 1 0 0 6 3 3 0 0 0 0-6zM3 20c0-4 2.5-6 6-6s6 2 6 6M16 5.5a3 3 0 0 1 0 5.5M17.5 14.5c2.3.7 3.5 2.5 3.5 5.5",
  access: "M8 11a4 4 0 1 0 0 8 4 4 0 0 0 0-8zM11 12l8-8M16 7l3 3",
  more: "M5 12h.01M12 12h.01M19 12h.01",
  leave: "M14 4H5v16h9M10 12h11M17.5 8.5 21 12l-3.5 3.5",
  sound: "M4 10v4h4l5 4V6L8 10zM16.5 9a4 4 0 0 1 0 6M19 6.5a8 8 0 0 1 0 11",
  silent: "M4 10v4h4l5 4V6L8 10zM17 10l4 4M21 10l-4 4",
  clock: "M12 4a8 8 0 1 0 0 16 8 8 0 0 0 0-16zM12 8v4l3 2",
  ready: "M4 17h16M5 17a7 7 0 0 1 14 0M12 10V8M3 20h18",
};

export const drawingOf = name => drawings[name];

export const icon = name => svg("svg", { viewBox: "0 0 24 24", class: "icon", "aria-hidden": "true" }, svg("path", { d: drawings[name] }));

/** For what only one kind of business has. */
export const addIcons = more => { Object.assign(drawings, more); };
