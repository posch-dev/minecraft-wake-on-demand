import { Field } from "@base-ui/react/field";

import { cn } from "@/lib/cn";

import { InfoIcon } from "./info";
import { Suffix } from "./suffix";

// label (hideLabel: for screen readers only) + input + hint (+ info icon with details, error under the field), one look for every text setting
export function TextField({ label, hideLabel, hint, info, error, suffix, ...input }: { label: string; hideLabel?: boolean; hint?: string; info?: string; error?: string; suffix?: string } & React.ComponentProps<"input">) {
  return (
    <Field.Root invalid={!!error} className="flex flex-col gap-2">
      <div className={cn("flex items-center", hideLabel && "sr-only")}>
        <Field.Label className="text-sm font-bold">{label}</Field.Label>
        {info && <InfoIcon about={label} text={info} />}
      </div>
      <Suffix text={suffix}>
        <Field.Control
          {...input}
          className={cn("edge h-12 bg-ground px-3 font-mono text-base text-ink placeholder:text-muted focus-visible:outline-sky disabled:cursor-not-allowed disabled:opacity-40", suffix && "pr-34")}
        />
      </Suffix>
      {hint && !error && <Field.Description className="text-sm text-muted">{hint}</Field.Description>}
      <Field.Error match role="alert" className="text-sm font-bold text-blood">
        {error}
      </Field.Error>
    </Field.Root>
  );
}
