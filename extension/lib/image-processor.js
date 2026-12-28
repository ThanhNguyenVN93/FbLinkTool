const MAX_DIMENSION = 1200;
const MAX_FILE_SIZE_BYTES = 5 * 1024 * 1024;

export function arrayBufferToBase64(buffer) {
  const bytes = new Uint8Array(buffer);
  const chunkSize = 0x8000;
  let binary = "";
  for (let i = 0; i < bytes.length; i += chunkSize) {
    binary += String.fromCharCode(...bytes.subarray(i, i + chunkSize));
  }
  return btoa(binary);
}

export function utf8ToBase64(str) {
  const bytes = new TextEncoder().encode(str);
  return arrayBufferToBase64(bytes.buffer);
}

async function encodeCanvasJpeg(canvas, quality = 0.85) {
  return canvas.convertToBlob({ type: "image/jpeg", quality });
}

/**
 * Fetches an image (from URL or Blob/File), resizes to max 1200px, and encodes as JPEG.
 */
export async function fetchAndProcessImage(source, slug) {
  let blob;
  if (typeof source === "string") {
    const resp = await fetch(source, {
      redirect: "follow",
      signal: AbortSignal.timeout(20000),
    });
    if (!resp.ok) {
      throw new Error(`HTTP ${resp.status} fetching image`);
    }
    blob = await resp.blob();
  } else if (source instanceof Blob) {
    blob = source;
  } else {
    throw new Error("Unsupported image source");
  }

  const bitmap = await createImageBitmap(blob);
  let width = bitmap.width;
  let height = bitmap.height;

  if (width > MAX_DIMENSION || height > MAX_DIMENSION) {
    const scale = Math.min(MAX_DIMENSION / width, MAX_DIMENSION / height);
    width = Math.round(width * scale);
    height = Math.round(height * scale);
  }

  const canvas = new OffscreenCanvas(width, height);
  const ctx = canvas.getContext("2d");
  ctx.fillStyle = "#ffffff";
  ctx.fillRect(0, 0, width, height);
  ctx.drawImage(bitmap, 0, 0, width, height);
  bitmap.close();

  let outBlob = await encodeCanvasJpeg(canvas, 0.85);
  if (outBlob.size > MAX_FILE_SIZE_BYTES) {
    outBlob = await encodeCanvasJpeg(canvas, 0.65);
  }

  const buf = await outBlob.arrayBuffer();
  return {
    fileName: `${slug}.jpg`,
    width,
    height,
    base64: arrayBufferToBase64(buf),
    blob: outBlob,
  };
}

/**
 * Generates a 1200x630 fallback OG image with gradient background and title text.
 */
export async function generateFallbackOgImage(title, domain, slug) {
  const w = 1200;
  const h = 630;
  const canvas = new OffscreenCanvas(w, h);
  const ctx = canvas.getContext("2d");

  const grad = ctx.createLinearGradient(0, 0, w, h);
  grad.addColorStop(0, "#0f172a");
  grad.addColorStop(1, "#1e40af");
  ctx.fillStyle = grad;
  ctx.fillRect(0, 0, w, h);

  ctx.fillStyle = "#93c5fd";
  ctx.font = "bold 28px system-ui, -apple-system, Segoe UI, sans-serif";
  ctx.fillText((domain || "FB LINK TOOL").toUpperCase(), 80, 110);

  ctx.fillStyle = "#ffffff";
  ctx.font = "bold 48px system-ui, -apple-system, Segoe UI, sans-serif";
  const words = (title || "Shared Link").split(/\s+/);
  const maxWidth = w - 160;
  let line = "";
  let y = 200;
  const lineHeight = 64;

  for (const word of words) {
    const testLine = line ? `${line} ${word}` : word;
    if (ctx.measureText(testLine).width > maxWidth && line) {
      ctx.fillText(line, 80, y);
      line = word;
      y += lineHeight;
      if (y > h - 80) break;
    } else {
      line = testLine;
    }
  }
  if (line && y <= h - 60) {
    ctx.fillText(line, 80, y);
  }

  const outBlob = await encodeCanvasJpeg(canvas, 0.85);
  const buf = await outBlob.arrayBuffer();
  return {
    fileName: `${slug}.jpg`,
    width: w,
    height: h,
    base64: arrayBufferToBase64(buf),
    blob: outBlob,
  };
}
