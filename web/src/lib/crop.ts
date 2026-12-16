// visible square of the picture: its side in picture pixels and its centre; the dialog draws it, the export draws the same one smaller
export interface Crop {
  side: number;
  cx: number;
  cy: number;
}

// the most one can zoom in beyond "fills the square"
export const MAX_ZOOM = 8;

// squeezes the centre back so the picture never leaves a gap bigger than it has to; a picture smaller than the square stays centred
export function clampCrop(c: Crop, w: number, h: number): Crop {
  const side = Math.min(Math.max(c.side, minSide(w, h)), maxSide(w, h));
  const fit = (centre: number, len: number) => (side >= len ? len / 2 : Math.min(Math.max(centre, side / 2), len - side / 2));
  return { side, cx: fit(c.cx, w), cy: fit(c.cy, h) };
}

export const minSide = (w: number, h: number) => Math.min(w, h) / MAX_ZOOM;

// biggest square: the whole picture fits (bars around a rectangular one stay empty)
export const maxSide = (w: number, h: number) => Math.max(w, h);

export const startCrop = (w: number, h: number): Crop => clampCrop({ side: Math.min(w, h), cx: w / 2, cy: h / 2 }, w, h);

// slider position 0 (whole picture) to 1 (zoomed in), steps feel even because the scale is logarithmic
export const zoomAt = (side: number, w: number, h: number) => Math.log(maxSide(w, h) / side) / Math.log(maxSide(w, h) / minSide(w, h));

export function withZoom(c: Crop, t: number, w: number, h: number): Crop {
  return clampCrop({ ...c, side: maxSide(w, h) * Math.pow(minSide(w, h) / maxSide(w, h), t) }, w, h);
}

export const drag = (c: Crop, dx: number, dy: number, viewSize: number, w: number, h: number): Crop =>
  clampCrop({ ...c, cx: c.cx - (dx * c.side) / viewSize, cy: c.cy - (dy * c.side) / viewSize }, w, h);

// pinch or wheel: the square shrinks by factor (above 1 = zoom in) around its centre
export const zoomBy = (c: Crop, factor: number, w: number, h: number): Crop => clampCrop({ ...c, side: c.side / factor }, w, h);

// draws the square at size x size; picture pixels stay sharp when blown up, smooth when shrunk
export function drawCrop(ctx: CanvasRenderingContext2D, img: CanvasImageSource, w: number, h: number, c: Crop, size: number, checker = false) {
  ctx.clearRect(0, 0, size, size);
  if (checker) {
    const cell = size / 16;
    for (let i = 0; i < 16; i++) {
      for (let j = 0; j < 16; j++) {
        ctx.fillStyle = (i + j) % 2 ? "#3a404a" : "#2c313a";
        ctx.fillRect(i * cell, j * cell, cell, cell);
      }
    }
  }
  const k = size / c.side;
  ctx.imageSmoothingEnabled = k < 1;
  ctx.imageSmoothingQuality = "high";
  ctx.drawImage(img, (c.side / 2 - c.cx) * k, (c.side / 2 - c.cy) * k, w * k, h * k);
}
