import { Popover } from "@base-ui/react/popover";
import { Info, TriangleAlert } from "lucide-react";

import { cn } from "@/lib/cn";

// small "i" that explains a setting: hover, focus + Enter or tap; warn = the same as an orange warning sign for a risk
export function InfoIcon({ about, text, warn }: { about: string; text: string; warn?: boolean }) {
  const Icon = warn ? TriangleAlert : Info;
  return (
    <Popover.Root>
      <Popover.Trigger data-info openOnHover delay={150} closeDelay={80} aria-label={(warn ? "Warning about " : "About ") + about} className={cn("-my-2 inline-flex size-10 shrink-0 cursor-pointer items-center justify-center", warn ? "text-amber" : "text-muted hover:text-ink")}>
        <Icon className={warn ? "size-5" : "size-4"} />
      </Popover.Trigger>
      <Popover.Portal>
        <Popover.Positioner sideOffset={2} collisionPadding={8} className="z-50">
          <Popover.Popup className="edge max-w-64 bg-raised px-3 py-2 text-sm shadow-lg shadow-scrim transition-opacity duration-100 data-ending-style:opacity-0 data-starting-style:opacity-0">{text}</Popover.Popup>
        </Popover.Positioner>
      </Popover.Portal>
    </Popover.Root>
  );
}
