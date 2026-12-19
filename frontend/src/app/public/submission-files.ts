/** Rules for files attached to a reader submission. The API checks them again from the file contents. */
export const MAX_FILES = 3;
export const MAX_FILE_BYTES = 8 * 1024 * 1024;
export const FILE_ACCEPT = 'image/jpeg,image/png,image/webp,.pdf,.docx,.txt';
const MAX_PHOTO_SIDE = 2400;

/** Returns the file to send, or throws an Error with a message for the reader. */
export async function prepareFile(file: File): Promise<File> {
  let ready = file;
  if (file.type.startsWith('image/') || /\.(jpe?g|png|webp|heic|heif)$/i.test(file.name)) ready = await shrinkPhoto(file);
  else if (!/\.(pdf|docx|txt)$/i.test(file.name)) {
    throw new Error(`“${file.name}” can't be attached. Please choose a photo, or a PDF, Word (.docx) or text (.txt) file.`);
  }
  if (!ready.size) throw new Error(`“${file.name}” is empty.`);
  if (ready.size > MAX_FILE_BYTES) throw new Error(`“${file.name}” is too big. Each file can be up to ${MAX_FILE_BYTES / 1024 / 1024} MB.`);
  return ready;
}

/**
 * Redraws the photo at a sensible size for the web. This makes large phone photos quick to send, turns them
 * the right way up, and leaves out hidden details such as the place where the photo was taken.
 */
async function shrinkPhoto(file: File): Promise<File> {
  let bitmap: ImageBitmap;
  try { bitmap = await createImageBitmap(file, { imageOrientation: 'from-image' }); } catch {
    throw new Error(`“${file.name}” could not be opened as a photo. Please save it as a JPG and try again.`);
  }
  const scale = Math.min(1, MAX_PHOTO_SIDE / Math.max(bitmap.width, bitmap.height));
  const canvas = document.createElement('canvas');
  canvas.width = Math.max(1, Math.round(bitmap.width * scale));
  canvas.height = Math.max(1, Math.round(bitmap.height * scale));
  const ctx = canvas.getContext('2d')!;
  ctx.fillStyle = '#fff';
  ctx.fillRect(0, 0, canvas.width, canvas.height);
  ctx.drawImage(bitmap, 0, 0, canvas.width, canvas.height);
  bitmap.close();
  const blob = await new Promise<Blob | null>(done => canvas.toBlob(done, 'image/jpeg', 0.85));
  if (!blob) throw new Error(`“${file.name}” could not be prepared. Please try a smaller photo.`);
  return new File([blob], file.name.replace(/\.[^.]+$/, '') + '.jpg', { type: 'image/jpeg' });
}

export function fileSize(bytes: number): string {
  return bytes < 1024 * 1024 ? `${Math.max(1, Math.round(bytes / 1024))} KB` : `${(bytes / 1024 / 1024).toFixed(1)} MB`;
}
