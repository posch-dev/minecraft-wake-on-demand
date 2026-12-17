import { LogIn, RotateCw } from "lucide-react";
import { useState, type FormEvent } from "react";

import { Button } from "@/components/ui/button";
import { Card } from "@/components/ui/card";
import { TextField } from "@/components/ui/text-field";
import { UsernameForManagers } from "@/components/UsernameForManagers";
import { ApiError } from "@/lib/api";
import { login } from "@/lib/auth";

const unreachable = "McWOD does not answer. Is it running?";

// password only (one user); without a password set it points to mcwod web-password
export function Login({ hasPassword, down }: { hasPassword: boolean; down?: boolean }) {
  const [password, setPassword] = useState("");
  const [error, setError] = useState<string>();
  const [busy, setBusy] = useState(false);

  async function submit(e: FormEvent) {
    e.preventDefault();
    setBusy(true);
    setError(undefined);
    try {
      await login(password);
    } catch (err) {
      setError(err instanceof ApiError ? err.message : unreachable);
      setPassword("");
    } finally {
      setBusy(false);
    }
  }

  return (
    <div className="flex min-h-full flex-col items-center justify-center gap-6 p-4 sm:p-8">
      <span className="heading-pixel text-lg text-grass-hi">McWOD</span>
      <Card className="w-full max-w-sm">
        <h1 className="heading-pixel mb-6 text-base">{hasPassword && !down ? "Log in" : "No login yet"}</h1>
        {down ? (
          <Reload text={unreachable} />
        ) : hasPassword ? (
          <form onSubmit={submit} className="flex flex-col gap-6">
            <UsernameForManagers />
            <TextField label="Password" type="password" autoComplete="current-password" autoFocus value={password} onChange={(e) => setPassword(e.target.value)} error={error} />
            <Button kind="main" type="submit" disabled={busy || !password}>
              <LogIn className="size-4" /> Log in
            </Button>
          </form>
        ) : (
          <Reload text="Set a password on the McWOD device:" command="mcwod web-password" />
        )}
      </Card>
    </div>
  );
}

function Reload({ text, command }: { text: string; command?: string }) {
  return (
    <div className="flex flex-col gap-4">
      <p className="text-sm text-muted">{text}</p>
      {command && <code className="edge block bg-ground px-3 py-3 font-mono text-base text-ink">{command}</code>}
      <Button onClick={() => location.reload()}>
        <RotateCw className="size-4" /> Reload
      </Button>
    </div>
  );
}
