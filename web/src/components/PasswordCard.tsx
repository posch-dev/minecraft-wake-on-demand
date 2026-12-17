import { KeyRound } from "lucide-react";
import { useState, type FormEvent } from "react";

import { Button } from "@/components/ui/button";
import { Card } from "@/components/ui/card";
import { TextField } from "@/components/ui/text-field";
import { UsernameForManagers } from "@/components/UsernameForManagers";
import { ApiError } from "@/lib/api";
import { changePassword, MIN_PASSWORD as MIN } from "@/lib/auth";

const empty = { current: "", next: "", repeat: "" };

// change the web password; the server ends every other login
export function PasswordCard() {
  const [f, setF] = useState(empty);
  const [errors, setErrors] = useState<Partial<typeof empty>>({});
  const [done, setDone] = useState(false);
  const [busy, setBusy] = useState(false);
  const field = (k: keyof typeof empty) => ({
    value: f[k],
    error: errors[k],
    onChange: (e: React.ChangeEvent<HTMLInputElement>) => {
      setF({ ...f, [k]: e.target.value });
      setErrors({ ...errors, [k]: undefined });
      setDone(false);
    },
  });

  async function submit(e: FormEvent) {
    e.preventDefault();
    if (f.next.length < MIN) return setErrors({ next: `At least ${MIN} characters.` });
    if (f.next !== f.repeat) return setErrors({ repeat: "Does not match the new password." });
    setBusy(true);
    try {
      await changePassword(f.current, f.next);
      setF(empty);
      setDone(true);
    } catch (err) {
      const text = err instanceof ApiError ? err.message : "McWOD does not answer.";
      setErrors(err instanceof ApiError && err.status === 400 ? { next: text } : { current: text });
    } finally {
      setBusy(false);
    }
  }

  return (
    <Card title="Web password">
      <form onSubmit={submit} className="flex flex-col gap-5">
        <UsernameForManagers />
        <TextField label="Current password" type="password" autoComplete="current-password" {...field("current")} />
        <TextField label="New password" type="password" autoComplete="new-password" hint={`At least ${MIN} characters`} {...field("next")} />
        <TextField label="Repeat new password" type="password" autoComplete="new-password" {...field("repeat")} />
        <div className="flex flex-wrap items-center gap-4">
          <Button kind="main" type="submit" disabled={busy || !f.current || !f.next || !f.repeat}>
            <KeyRound className="size-4" /> Change password
          </Button>
          {done && (
            <p role="status" className="text-sm font-bold text-grass-hi">
              Changed. Other devices are logged out.
            </p>
          )}
        </div>
      </form>
    </Card>
  );
}
