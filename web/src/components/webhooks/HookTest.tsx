import { useState } from "react";

import { ActionButton } from "@/components/ui/action-button";
import { api } from "@/lib/api";
import { plainFailure, toHook, validUrl, type Draft } from "@/lib/webhooks";

export function HookTest({ draft }: { draft: Draft }) {
  const [result, setResult] = useState<{ ok: boolean; text: string } | null>(null);
  const [busy, setBusy] = useState(false);

  const send = async () => {
    setBusy(true);
    setResult(null);
    try {
      const r = await api.post<{ host: string; error?: string }>("/webhooks/test", { hook: toHook(draft) });
      setResult(r.error ? { ok: false, text: plainFailure(r.error) } : { ok: true, text: `Sent to ${r.host}. Look for "McWOD started" there.` });
    } catch (e) {
      setResult({ ok: false, text: e instanceof Error && e.message ? e.message : "The test could not be sent." });
    } finally {
      setBusy(false);
    }
  };

  return (
    <div className="flex flex-wrap items-center gap-x-4 gap-y-2 py-2">
      <ActionButton hint="Sends one test message now, also unsaved" locked={validUrl(draft.url) ? undefined : "Enter a valid http(s) URL first"} busy={busy} onClick={() => void send()}>
        Send test
      </ActionButton>
      {result && (
        <p role="status" className={result.ok ? "min-w-0 flex-1 text-sm text-grass-hi" : "min-w-0 flex-1 text-sm font-bold text-blood"}>
          {result.text}
        </p>
      )}
    </div>
  );
}
