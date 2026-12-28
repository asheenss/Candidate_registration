/** The shape and size of the photo on the ID card. Sharp enough for the downloaded image. */
export const PHOTO_WIDTH = 480;
export const PHOTO_HEIGHT = 600;

/**
 * Crops a photo to the shape of the ID card and shrinks it. Drawing it again also turns it upright and drops hidden
 * data, such as the place where it was taken.
 */
export async function preparePhoto(file: Blob): Promise<Blob> {
  const image = await createImageBitmap(file);
  const canvas = document.createElement('canvas');
  canvas.width = PHOTO_WIDTH;
  canvas.height = PHOTO_HEIGHT;
  const context = canvas.getContext('2d');
  if (!context) throw new Error('Drawing is not supported.');

  context.fillStyle = '#fff'; // Behind transparent pictures.
  context.fillRect(0, 0, PHOTO_WIDTH, PHOTO_HEIGHT);
  context.imageSmoothingQuality = 'high';
  context.drawImage(image, ...cropToCard(image), 0, 0, PHOTO_WIDTH, PHOTO_HEIGHT);
  image.close();
  return toBlob(canvas, 'image/jpeg');
}

/** The part of a picture that fills the card's photo: x, y, width and height. Heads are usually near the top. */
export function cropToCard({
  width,
  height,
}: {
  width: number;
  height: number;
}): [number, number, number, number] {
  const scale = Math.min(width / PHOTO_WIDTH, height / PHOTO_HEIGHT);
  const w = PHOTO_WIDTH * scale;
  const h = PHOTO_HEIGHT * scale;
  return [(width - w) / 2, (height - h) / 4, w, h];
}

export function toBlob(canvas: HTMLCanvasElement, type: string): Promise<Blob> {
  return new Promise((resolve, reject) =>
    canvas.toBlob(
      (blob) => (blob ? resolve(blob) : reject(new Error('The image is empty.'))),
      type,
      0.9,
    ),
  );
}

/** An address for an <img>, which holds the picture itself and so needs no cleaning up. */
export function toDataUrl(picture: Blob): Promise<string> {
  return new Promise((resolve, reject) => {
    const reader = new FileReader();
    reader.onload = () => resolve(reader.result as string);
    reader.onerror = () => reject(reader.error);
    reader.readAsDataURL(picture);
  });
}
