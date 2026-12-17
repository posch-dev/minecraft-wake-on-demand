import { ArrowLeft, ArrowRight, Check, Save } from "lucide-react";

import { Button } from "@/components/ui/button";
import { Card } from "@/components/ui/card";
import { DuckStep } from "@/components/setup/DuckStep";
import { ExistingConfig } from "@/components/setup/ExistingConfig";
import { JobMessage } from "@/components/setup/JobMessage";
import { OldConfigKept } from "@/components/setup/OldConfigKept";
import { PasswordStep } from "@/components/setup/PasswordStep";
import { SaveStep } from "@/components/setup/SaveStep";
import { ServerStep } from "@/components/setup/ServerStep";
import { SignInStep } from "@/components/setup/SignInStep";
import { SleepStep } from "@/components/setup/SleepStep";
import { cn } from "@/lib/cn";
import { steps, useSetup, type Setup as SetupState } from "@/lib/useSetup";

const bodies = [PasswordStep, ServerStep, SignInStep, SleepStep, DuckStep, SaveStep];

const nextLabel = (s: SetupState) => (s.step === steps.length - 1 ? "Save" : s.step === 2 && !s.signedIn ? "Sign in" : "Next");

// setup mode: the setup steps, one at a time; everything is checked by the server
export function Setup() {
  const s = useSetup();
  const Body = bodies[s.step];
  const last = s.step === steps.length - 1;
  if (!s.loaded) return null;
  if (s.existing || s.oldConfig)
    return (
      <div className="flex min-h-full flex-col items-center gap-6 p-4 sm:p-8">
        <span className="heading-pixel text-lg text-grass-hi">McWOD</span>
        <Card className="w-full max-w-xl">
          {s.oldConfig ? <OldConfigKept path={s.oldConfig} /> : <ExistingConfig s={s} />}
        </Card>
      </div>
    );
  return (
    <div className="flex min-h-full flex-col items-center gap-6 p-4 sm:p-8">
      <span className="heading-pixel text-lg text-grass-hi">McWOD</span>
      <ol className="flex w-full max-w-xl gap-1.5" aria-label="Setup progress">
        {steps.map((name, i) => (
          <li key={name} title={name} className={cn("edge h-3 flex-1", i < s.step ? "bg-grass" : i === s.step ? "bg-grass-hi" : "bg-raised")} />
        ))}
      </ol>
      <Card className="w-full max-w-xl">
        <p className="mb-2 text-sm text-muted tabular-nums">
          Step {s.step + 1} of {steps.length}
        </p>
        <h1 className="heading-pixel mb-6 text-base">{steps[s.step]}</h1>
        <form
          className="flex flex-col gap-6"
          onSubmit={(e) => {
            e.preventDefault();
            s.next();
          }}
        >
          <Body s={s} />
          <div className="mt-2 flex justify-between gap-3">
            <Button type="button" onClick={s.back} disabled={s.step === 0 || s.busy || s.saving}>
              <ArrowLeft className="size-4" /> Back
            </Button>
            <Button kind="main" type="submit" disabled={!s.ok}>
              {nextLabel(s)} {last ? <Save className="size-4" /> : s.step === 2 && !s.signedIn ? <Check className="size-4" /> : <ArrowRight className="size-4" />}
            </Button>
          </div>
        </form>
        <div className="mt-4">
          <JobMessage job={s.mojang} muted />
        </div>
      </Card>
    </div>
  );
}
