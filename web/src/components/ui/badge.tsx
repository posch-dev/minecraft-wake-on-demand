import type { ReactNode } from "react";

import { cn } from "@/lib/cn";

const tones = {
  plain: "border-line text-ink",
  active: "border-grass text-grass-hi",
  waiting: "border-amber text-amber",
  bad: "border-blood text-blood",
  op: "border-violet text-violet",
  listed: "border-sky text-sky",
};

// a word that looks like a part, not like a button: flat, thin frame, no bevel
export function Badge({ tone = "plain", children }: { tone?: keyof typeof tones; children: ReactNode }) {
  return <span className={cn("inline-flex h-6 shrink-0 cursor-default items-center border-2 px-1.5 text-xs font-bold whitespace-nowrap select-none", tones[tone])}>{children}</span>;
}
