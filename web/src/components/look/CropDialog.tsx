import { useEffect, useRef, useState } from "react";

import { Button } from "@/components/ui/button";
import { DialogActions } from "@/components/ui/dialog-actions";
import { Modal } from "@/components/ui/modal";
import { Slider } from "@/components/ui/slider";
import { clampCrop, drag, drawCrop, startCrop, withZoom, zoomAt, zoomBy, type Crop } from "@/lib/crop";

const VIEW = 256;
const OUT = 64;
const KEY_STEP = 8;
const WHEEL_STEP = 1.1;

interface Loaded {
  bmp: ImageBitmap;
  crop: Crop;
}

// crop like a profile picture: drag to move, wheel / pinch / slider to zoom; Use icon hands over a 64x64 png
function Editor({ file, onClose, onSave }: { file: File; onClose: () => void; onSave: (png: Blob) => Promise<string | null> }) {
  const [loaded, setLoaded] = useState<Loaded | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);
  const canvas = useRef<HTMLCanvasElement>(null);
  const fingers = useRef(new Map<number, { x: number; y: number }>());

  useEffect(() => {
    let gone = false;
    let bmp: ImageBitmap | undefined;
    createImageBitmap(file).then(
      (b) => {
        bmp = b;
        if (gone) return b.close();
        setLoaded({ bmp: b, crop: startCrop(b.width, b.height) });
      },
      () => !gone && setError("The browser cannot read this file as an image."),
    );
    return () => {
      gone = true;
      bmp?.close();
    };
  }, [file]);

  useEffect(() => {
    const ctx = canvas.current?.getContext("2d");
    if (ctx && loaded) drawCrop(ctx, loaded.bmp, loaded.bmp.width, loaded.bmp.height, loaded.crop, VIEW, true);
  }, [loaded]);

  const change = (f: (c: Crop, w: number, h: number) => Crop) => setLoaded((l) => l && { ...l, crop: f(l.crop, l.bmp.width, l.bmp.height) });

  const move = (e: React.PointerEvent<HTMLCanvasElement>) => {
    const was = fingers.current.get(e.pointerId);
    if (!was) return;
    const now = { x: e.clientX, y: e.clientY };
    const others = [...fingers.current].filter(([id]) => id !== e.pointerId).map(([, p]) => p);
    if (others.length === 0) {
      const size = e.currentTarget.getBoundingClientRect().width;
      change((c, w, h) => drag(c, now.x - was.x, now.y - was.y, size, w, h));
    } else {
      const apart = (a: { x: number; y: number }, b: { x: number; y: number }) => Math.hypot(a.x - b.x, a.y - b.y);
      const before = apart(was, others[0]);
      if (before > 0) change((c, w, h) => zoomBy(c, apart(now, others[0]) / before, w, h));
    }
    fingers.current.set(e.pointerId, now);
  };

  const key = (e: React.KeyboardEvent) => {
    const arrows: Record<string, [number, number]> = { ArrowLeft: [KEY_STEP, 0], ArrowRight: [-KEY_STEP, 0], ArrowUp: [0, KEY_STEP], ArrowDown: [0, -KEY_STEP] };
    if (arrows[e.key]) change((c, w, h) => drag(c, arrows[e.key][0], arrows[e.key][1], VIEW, w, h));
    else if (e.key === "+" || e.key === "-") change((c, w, h) => zoomBy(c, e.key === "+" ? WHEEL_STEP : 1 / WHEEL_STEP, w, h));
    else return;
    e.preventDefault();
  };

  const use = async () => {
    if (!loaded) return;
    const out = document.createElement("canvas");
    out.width = out.height = OUT;
    drawCrop(out.getContext("2d")!, loaded.bmp, loaded.bmp.width, loaded.bmp.height, clampCrop(loaded.crop, loaded.bmp.width, loaded.bmp.height), OUT);
    const png = await new Promise<Blob | null>((ok) => out.toBlob(ok, "image/png"));
    setBusy(true);
    setError(png ? await onSave(png) : "Could not make the png.");
    setBusy(false);
  };

  return (
    <Modal
      open
      title="Crop icon"
      onClose={onClose}
      actions={
        <DialogActions onCancel={onClose}>
          <Button kind="main" disabled={!loaded || busy} onClick={() => void use()}>
            Use icon
          </Button>
        </DialogActions>
      }
    >
      <canvas
        ref={canvas}
        width={VIEW}
        height={VIEW}
        tabIndex={0}
        aria-label="Icon crop: drag to move, plus and minus to zoom"
        onPointerDown={(e) => {
          e.currentTarget.setPointerCapture(e.pointerId);
          fingers.current.set(e.pointerId, { x: e.clientX, y: e.clientY });
        }}
        onPointerMove={move}
        onPointerUp={(e) => fingers.current.delete(e.pointerId)}
        onPointerCancel={(e) => fingers.current.delete(e.pointerId)}
        onWheel={(e) => change((c, w, h) => zoomBy(c, e.deltaY < 0 ? WHEEL_STEP : 1 / WHEEL_STEP, w, h))}
        onKeyDown={key}
        className="edge mx-auto mb-2 aspect-square w-64 max-w-full cursor-grab touch-none bg-ground [image-rendering:pixelated] focus-visible:outline-sky active:cursor-grabbing"
      />
      {loaded && <Slider label="Zoom" value={zoomAt(loaded.crop.side, loaded.bmp.width, loaded.bmp.height)} onChange={(t) => change((c, w, h) => withZoom(c, t, w, h))} />}
      {error && (
        <p role="alert" className="my-2 text-sm font-bold text-blood">
          {error}
        </p>
      )}
    </Modal>
  );
}

// the crop box over the page; starts fresh for every file
export function CropDialog({ file, onClose, onSave }: { file: File | null; onClose: () => void; onSave: (png: Blob) => Promise<string | null> }) {
  return file && <Editor file={file} onClose={onClose} onSave={async (png) => (await onSave(png)) ?? (onClose(), null)} />;
}
