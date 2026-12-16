import type { ReactNode } from "react";

import { Button, type ButtonProps } from "./button";
import { offlineReason, useDashboard } from "@/lib/live";
import { Hint } from "./hint";

// button that says why it is off: hover, focus or a tap on the grey button shows the reason, otherwise the hint if there is one
export function ActionButton({ hint, detail, locked, busy, children, ...props }: { hint?: string; detail?: string; locked?: string; busy?: boolean; children: ReactNode } & ButtonProps) {
  const offline = offlineReason(useDashboard());
  const lock = locked ?? offline;
  const why = lock ?? hint;
  const button = (
    <Button {...props} disabled={!!lock || busy || props.disabled}>
      {children}
    </Button>
  );
  if (!why) return button;
  return (
    <Hint short={why} detail={lock ? undefined : detail} className="inline-flex" wraps={lock ? undefined : "button"}>
      {button}
    </Hint>
  );
}
