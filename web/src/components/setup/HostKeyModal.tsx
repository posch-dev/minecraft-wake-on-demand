import { useRef } from "react";

import { Button } from "@/components/ui/button";
import { Modal } from "@/components/ui/modal";
import { api } from "@/lib/api";
import type { Job } from "@/lib/setup";

// the server shows a key McWOD does not know: trust it (saved to known_hosts) or abort; abort is preselected
export function HostKeyModal({ job }: { job?: Job }) {
  const abort = useRef<HTMLButtonElement>(null);
  const answer = (trust: boolean) => void api.post("/setup/trust", { trust });
  const key = job?.host_key;
  return (
    <Modal
      open={!!key}
      title="Unknown server key"
      onClose={() => answer(false)}
      initialFocus={abort}
      actions={
        <>
          <Button kind="main" onClick={() => answer(true)}>
            Trust and connect
          </Button>
          <Button ref={abort} onClick={() => answer(false)}>
            Abort setup
          </Button>
        </>
      }
    >
      <p className="mb-2 text-sm">The server PC shows this {key?.type} key:</p>
      <p className="edge mb-3 bg-ground p-2 font-mono text-sm break-all">{key?.fingerprint}</p>
      <p className="mb-5 text-sm text-muted">Trust it and continue? Trusting saves it to known_hosts, so McWOD only connects to this server from now on.</p>
    </Modal>
  );
}
