import { TextField } from "@/components/ui/text-field";
import type { Setup } from "@/lib/useSetup";

import { HostKeyModal } from "./HostKeyModal";
import { JobMessage } from "./JobMessage";

// one-time password login that sets up McWOD's own limited access; Next signs in
export function SignInStep({ s }: { s: Setup }) {
  return (
    <>
      <p className="text-sm text-muted">
        McWOD signs in once and sets up its own limited access: it can only start and stop the Minecraft server and put the PC to sleep. The password is not saved.
      </p>
      <TextField label="User name on the server PC" autoComplete="off" autoCapitalize="off" spellCheck={false} autoFocus info="The server PC needs Docker and an SSH server (Linux: openssh-server). To put the PC to sleep, the user also needs a sudo rule for systemctl suspend." {...s.text("ssh_user", "user")} />
      <TextField
        label="SSH port"
        type="number"
        min={1}
        max={65535}
        inputMode="numeric"
        info="Almost always 22. Only change it when the SSH server on the PC listens somewhere else."
        value={s.draft.ssh_port || ""}
        onChange={(e) => s.setSshPort(e.target.value)}
        error={s.problemOf("port")}
        disabled={s.signedIn}
      />
      <TextField
        label="Password"
        type="password"
        autoComplete="off"
        hint="Used once, not saved"
        info="Next signs in, sets everything up (also a docker-compose.yml and a random RCON password) and takes a few seconds."
        value={s.sshPassword}
        onChange={(e) => s.setSshPassword(e.target.value)}
        disabled={s.signedIn}
      />
      <JobMessage job={s.jobOf("ssh")} />
      <HostKeyModal job={s.jobOf("ssh")} />
    </>
  );
}
