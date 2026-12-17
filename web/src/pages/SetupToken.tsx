import { KeyRound } from "lucide-react";
import { useEffect, useRef, useState, type FormEvent } from "react";

import { Button } from "@/components/ui/button";
import { Card } from "@/components/ui/card";
import { TextField } from "@/components/ui/text-field";
import { ApiError } from "@/lib/api";
import { unlockSetup } from "@/lib/auth";

// setup mode: token from the link (?token=) or typed in, same check and backoff either way
export function SetupToken() {
  const [token, setToken] = useState("");
  const [error, setError] = useState<string>();
  const [busy, setBusy] = useState(false);
  const fromLink = useRef(new URLSearchParams(location.search).get("token"));

  async function unlock(value: string) {
    setBusy(true);
    setError(undefined);
    try {
      await unlockSetup(value);
    } catch (err) {
      setError(err instanceof ApiError ? err.message : "McWOD does not answer. Is it running?");
    } finally {
      setBusy(false);
    }
  }

  useEffect(() => {
    const t = fromLink.current;
    if (!t) return;
    fromLink.current = null;
    // off the address bar, so it doesn't end up in history or a screenshot
    history.replaceState(null, "", location.pathname + location.hash);
    setToken(t);
    void unlock(t);
  }, []);

  function submit(e: FormEvent) {
    e.preventDefault();
    void unlock(token);
  }

  return (
    <div className="flex min-h-full flex-col items-center justify-center gap-6 p-4 sm:p-8">
      <span className="heading-pixel text-lg text-grass-hi">McWOD</span>
      <Card className="w-full max-w-sm">
        <h1 className="heading-pixel mb-6 text-base">Setup</h1>
        <form onSubmit={submit} className="flex flex-col gap-6">
          <TextField
            label="Setup token"
            hint="Shown on the McWOD device"
            info="Printed by the installer or by mcwod setup, like ABCD-EFGH."
            autoComplete="off"
            autoCapitalize="characters"
            spellCheck={false}
            autoFocus
            placeholder="ABCD-EFGH"
            value={token}
            onChange={(e) => setToken(e.target.value)}
            error={error}
          />
          <Button kind="main" type="submit" disabled={busy || !token.trim()}>
            <KeyRound className="size-4" /> Start setup
          </Button>
        </form>
      </Card>
    </div>
  );
}
