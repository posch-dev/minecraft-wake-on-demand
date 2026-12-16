import { Button as BaseButton } from "@base-ui/react/button";
import { cva, type VariantProps } from "class-variance-authority";
import type { ComponentProps } from "react";

import { cn } from "@/lib/cn";

const button = cva(
  "edge inline-flex h-11 select-none items-center justify-center gap-2 px-4 text-sm font-bold active:edge-pressed active:translate-y-px data-disabled:cursor-not-allowed data-disabled:opacity-40",
  {
    variants: {
      kind: {
        normal: "bg-raised text-ink hover:bg-line",
        main: "bg-grass text-on-solid hover:bg-grass-hi",
        danger: "bg-blood/90 text-on-solid hover:bg-blood",
        ghost: "border-transparent bg-transparent shadow-none hover:bg-line",
      },
    },
    defaultVariants: { kind: "normal" },
  },
);

export type ButtonProps = ComponentProps<typeof BaseButton> & VariantProps<typeof button>;

// shadcn-style button on Base UI; main = one per area, danger = rose
export function Button({ kind, className, ...props }: ButtonProps) {
  return <BaseButton className={cn(button({ kind }), className)} {...props} />;
}
