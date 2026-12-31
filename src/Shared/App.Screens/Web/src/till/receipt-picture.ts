/** The logo of a receipt. Without it, a receipt is still complete. */
export async function readPicture(logo: string | null | undefined): Promise<ImageBitmap | null> {
  if (!logo) return null;
  try {
    return await createImageBitmap(new Blob([Uint8Array.from(atob(logo), letter => letter.charCodeAt(0))], { type: "image/png" }));
  } catch {
    return null;
  }
}
