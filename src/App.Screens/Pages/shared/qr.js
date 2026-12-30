// Draws a QR code from rows of 0 and 1. As lines, not as a picture, so that it is sharp in every size and on every printer.

import { svg } from "./dom.js";

export function drawCode(rows, title) {
  const path = rows.map((row, y) => [...row.matchAll(/1+/g)].map(run => `M${run.index} ${y}h${run[0].length}v1h-${run[0].length}z`).join("")).join("");
  return svg("svg", { viewBox: `0 0 ${rows.length} ${rows.length}`, role: "img", "aria-label": title, class: "qr", "shape-rendering": "crispEdges" }, svg("path", { d: path }));
}
