import { Dialog } from "@base-ui/react/dialog";
import { X } from "lucide-react";
import type { ReactNode, RefObject } from "react";

import { cn } from "@/lib/cn";

import { Button } from "./button";
import { COVERED, usePopupStack } from "./popup-stack";

// the one popup: title, content that scrolls when it gets long, the answers always in sight below it
export function Modal({ open, title, onClose, initialFocus, finalFocus, actions, className, children }: {
  open: boolean;
  title: string;
  onClose: () => void;
  initialFocus?: RefObject<HTMLElement | null>;
  finalFocus?: RefObject<HTMLElement | null>;
  // its buttons: one row, on the phone below each other in full width, no text ever wraps
  actions?: ReactNode;
  className?: string;
  children: ReactNode;
}) {
  const { covered, instant, release, canClose } = usePopupStack(open);
  return (
    <Dialog.Root open={open} onOpenChange={(o) => !o && canClose() && onClose()} onOpenChangeComplete={(o) => !o && release()}>
      <Dialog.Portal>
        <Dialog.Backdrop forceRender data-covered={covered || undefined} data-instant={instant || undefined} className={"fixed inset-0 z-40 bg-scrim transition-opacity duration-150 data-ending-style:opacity-0 data-starting-style:opacity-0 " + COVERED} />
        <Dialog.Popup
          data-covered={covered || undefined}
          data-instant={instant || undefined}
          inert={covered}
          initialFocus={initialFocus}
          finalFocus={finalFocus}
          className={cn("edge fixed top-[calc(var(--app-top)+var(--app-h)/2+(var(--safe-t)-var(--safe-b))/2)] left-[calc(50%+(var(--safe-l)-var(--safe-r))/2)] z-50 flex max-h-[calc(var(--app-h)-2rem-var(--safe-t)-var(--safe-b))] w-[min(28rem,calc(100vw-2rem-var(--safe-l)-var(--safe-r)))] -translate-x-1/2 -translate-y-1/2 flex-col bg-panel transition-opacity duration-150 data-ending-style:opacity-0 data-starting-style:opacity-0", COVERED, className)}
        >
          <div className="flex min-h-14 shrink-0 items-center justify-between gap-3 px-4 pt-2 sm:px-5">
            <Dialog.Title className="heading-pixel text-xs text-ink">{title}</Dialog.Title>
            {!actions && (
              <Dialog.Close render={<Button kind="ghost" className="-mr-3 size-11 px-0" aria-label="Close" />}>
                <X className="size-5" />
              </Dialog.Close>
            )}
          </div>
          <div className="relative min-h-0 flex-1 overflow-y-auto px-4 pt-2 pb-5 sm:px-5 [&>:last-child]:mb-0">{children}</div>
          {actions && <div className="flex shrink-0 flex-col gap-2 border-t border-line px-4 py-4 sm:px-5 md:flex-row md:gap-3 [&_button]:w-full [&_button]:whitespace-nowrap md:[&_button]:w-auto">{actions}</div>}
        </Dialog.Popup>
      </Dialog.Portal>
    </Dialog.Root>
  );
}
