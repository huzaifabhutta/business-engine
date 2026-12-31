// Makes a logo as small as a printer needs it, before it is sent. The engine takes no larger one.

const [MostWide, MostHigh] = [480, 240];

// As Base64, three bytes are four letters.
const MostLetters = Math.floor(30_000 / 3) * 4;

/** In shades of grey on white, which is how it is printed. */
export async function shrinkLogo(file: File): Promise<string> {
  const bitmap = await createImageBitmap(file);
  try {
    const fit = Math.min(1, MostWide / bitmap.width, MostHigh / bitmap.height);
    for (const part of [1, 0.75, 0.5, 0.35]) {
      const letters = drawGrey(bitmap, fit * part);
      if (letters.length <= MostLetters) return letters;
    }
  } finally { bitmap.close(); }
  throw new Error("The logo stays too large.");
}

function drawGrey(bitmap: ImageBitmap, scale: number): string {
  const canvas = document.createElement("canvas");
  canvas.width = Math.max(1, Math.round(bitmap.width * scale));
  canvas.height = Math.max(1, Math.round(bitmap.height * scale));
  const paper = canvas.getContext("2d");
  if (!paper) throw new Error("This browser cannot draw.");
  paper.fillStyle = "#ffffff";
  paper.fillRect(0, 0, canvas.width, canvas.height);
  paper.imageSmoothingQuality = "high";
  paper.drawImage(bitmap, 0, 0, canvas.width, canvas.height);

  // Not with a filter of the canvas, because Safari has none. Fewer shades make the file smaller, and nobody can see them on paper.
  const picture = paper.getImageData(0, 0, canvas.width, canvas.height);
  const dots = picture.data;
  for (let i = 0; i < dots.length; i += 4) {
    const grey = (dots[i] ?? 0) * 0.299 + (dots[i + 1] ?? 0) * 0.587 + (dots[i + 2] ?? 0) * 0.114;
    dots[i] = dots[i + 1] = dots[i + 2] = Math.round(grey / 17) * 17;
  }

  paper.putImageData(picture, 0, 0);
  return canvas.toDataURL("image/png").split(",")[1] ?? "";
}
