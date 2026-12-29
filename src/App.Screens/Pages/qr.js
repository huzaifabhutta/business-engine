// Draws a QR code from rows of 0 and 1. As lines, not as a picture, so that it is sharp in every size and on every printer.

// Only a name. Nothing is loaded from there.
const Space = "http://www.w3.org/2000/svg";

export function drawCode(rows, title) {
  const path = rows.map((row, y) => [...row.matchAll(/1+/g)].map(run => `M${run.index} ${y}h${run[0].length}v1h-${run[0].length}z`).join("")).join("");
  const code = create("svg", { viewBox: `0 0 ${rows.length} ${rows.length}`, role: "img", "aria-label": title, class: "qr", "shape-rendering": "crispEdges" });
  code.append(create("path", { d: path }));
  return code;
}

function create(tag, attributes) {
  const element = document.createElementNS(Space, tag);
  for (const [name, value] of Object.entries(attributes)) element.setAttribute(name, value);
  return element;
}
