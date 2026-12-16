import { Loader2 } from "lucide-react";

import { Button } from "@/components/ui/button";
import type { Setup } from "@/lib/useSetup";

// asked before the setup; the server refuses to replace the config without the yes
export function ExistingConfig({ s }: { s: Setup }) {
  return (
    <>
      <h1 className="heading-pixel mb-6 text-base">Config exists</h1>
      <p className="mb-2 [overflow-wrap:anywhere]">{s.existing} already exists. Replace it with a new one?</p>
      <p className="mb-6 text-sm text-amber">Replacing drops all settings in it, also webhooks, wake list and schedules. A copy of the old file is kept next to it.</p>
      <div className="flex flex-wrap gap-3">
        <Button kind="danger" onClick={s.replace} disabled={s.saving}>
          Replace it
        </Button>
        <Button onClick={() => void s.keep()} disabled={s.saving} autoFocus>
          Keep it and quit
        </Button>
      </div>
      {s.saving && (
        <p role="status" className="mt-4 flex items-center gap-2 text-sm text-amber">
          <Loader2 className="size-4 animate-spin motion-reduce:animate-none" /> Starting McWOD with the old config...
        </p>
      )}
      {s.saveError && (
        <p role="alert" className="mt-4 text-sm font-bold text-blood">
          {s.saveError}
        </p>
      )}
    </>
  );
}
