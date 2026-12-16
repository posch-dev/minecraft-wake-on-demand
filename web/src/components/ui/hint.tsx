import { Popover } from "@base-ui/react/popover";
import { useRef, useState, type ReactNode } from "react";

const HOVER_MS = 1000;

// block with more about what it wraps: after a second of hover, at once on a tap or Enter
export function Hint({ short, detail, children, className, wraps }: { short: string; detail?: string; children: ReactNode; className?: string; wraps?: "button" }) {
  const [open, setOpen] = useState(false);
  // the press may open a popup, the hint must not land on top of it
  const pressed = useRef(false);
  const press = () => {
    pressed.current = true;
    setOpen(false);
  };
  return (
    <Popover.Root open={open} onOpenChange={(o) => setOpen(o && !pressed.current)}>
      <Popover.Trigger openOnHover delay={HOVER_MS} closeDelay={80} nativeButton={false} render={wraps ? (props) => <span {...props} role="presentation" tabIndex={-1} onClickCapture={press} onPointerOverCapture={() => (pressed.current = false)} className={className} /> : <span tabIndex={0} className={className} />}>
        {children}
      </Popover.Trigger>
      <Popover.Portal>
        <Popover.Positioner sideOffset={8} className="z-50">
          <Popover.Popup className="edge max-w-64 bg-raised px-3 py-2 text-sm shadow-lg shadow-scrim data-ending-style:opacity-0 data-starting-style:opacity-0 transition-opacity duration-100">
            <p className="font-bold">{short}</p>
            {detail && <p className="mt-1 whitespace-pre-line text-muted">{detail}</p>}
          </Popover.Popup>
        </Popover.Positioner>
      </Popover.Portal>
    </Popover.Root>
  );
}
