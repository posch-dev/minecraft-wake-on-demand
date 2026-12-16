import { TextField } from "@/components/ui/text-field";
import { UsernameForManagers } from "@/components/UsernameForManagers";
import { MIN_PASSWORD } from "@/lib/auth";
import type { Setup } from "@/lib/useSetup";

// the web password, set when the setup is saved
export function PasswordStep({ s }: { s: Setup }) {
  return (
    <>
      <UsernameForManagers />
      <TextField label="Web password" type="password" autoComplete="new-password" autoFocus info="Logs you in to this web interface from now on. Change it later under McWOD." hint={`At least ${MIN_PASSWORD} characters`} value={s.password} onChange={(e) => s.setPassword(e.target.value)} error={s.passwordError} />
      <TextField label="Repeat password" type="password" autoComplete="new-password" value={s.repeat} onChange={(e) => s.setRepeat(e.target.value)} error={s.repeatError} />
    </>
  );
}
