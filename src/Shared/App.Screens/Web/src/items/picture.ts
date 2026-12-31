// Makes the picture of an item small before it is sent.

const [Width, Height] = [640, 480];

// The engine takes no larger one. As Base64, three bytes are four letters.
const MostLetters = Math.floor(80_000 / 3) * 4;

export interface Picture {
  /** What it looks like. A page of ours shows no pictures that are written out as text. */
  canvas: HTMLCanvasElement;

  /** As JPEG in Base64. */
  letters: string;
}

/** Fills the whole picture, and cuts off what is too wide or too high. */
export async function shrinkPicture(file: File): Promise<Picture> {
  const bitmap = await createImageBitmap(file);
  const canvas = document.createElement("canvas");
  [canvas.width, canvas.height] = [Width, Height];
  const paper = canvas.getContext("2d");
  if (!paper) throw new Error("This browser cannot draw.");
  const scale = Math.max(Width / bitmap.width, Height / bitmap.height);
  const [width, height] = [bitmap.width * scale, bitmap.height * scale];
  paper.fillStyle = "#ffffff";
  paper.fillRect(0, 0, Width, Height);
  paper.imageSmoothingQuality = "high";
  paper.drawImage(bitmap, (Width - width) / 2, (Height - height) / 2, width, height);
  bitmap.close();
  for (const quality of [0.82, 0.7, 0.55, 0.4, 0.25, 0.1]) {
    const letters = canvas.toDataURL("image/jpeg", quality).split(",")[1] ?? "";
    if (letters.length <= MostLetters) return { canvas, letters };
  }

  throw new Error("The picture stays too large.");
}
