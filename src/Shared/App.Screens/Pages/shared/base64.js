// Pictures travel as Base64 in both directions, and appear on a canvas, because a page may not load anything that has no address.

import { h } from "./dom.js";

/** Draws a picture as large as it is. */
export async function drawPicture(letters, type = "image/png", canvas = h("canvas", {})) {
  const bitmap = await createImageBitmap(new Blob([Uint8Array.from(atob(letters), letter => letter.charCodeAt(0))], { type }));
  canvas.width = bitmap.width;
  canvas.height = bitmap.height;
  canvas.getContext("2d").drawImage(bitmap, 0, 0);
  bitmap.close();
  return canvas;
}
