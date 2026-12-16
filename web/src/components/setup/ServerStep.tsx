import { ScanSearch, Search } from "lucide-react";

import { Button } from "@/components/ui/button";
import { TextField } from "@/components/ui/text-field";
import type { Setup } from "@/lib/useSetup";

import { JobMessage } from "./JobMessage";
import { ScanModal } from "./ScanModal";

export function ServerStep({ s }: { s: Setup }) {
  return (
    <>
      <TextField label="IP address" placeholder="192.168.1.50" inputMode="decimal" autoComplete="off" autoFocus info="The PC that runs the Minecraft server. McWOD wakes it up when someone joins. Use a fixed address." {...s.text("ip", "ip")} />
      <div>
        <Button onClick={s.scan} disabled={s.busy}>
          <ScanSearch className="size-4" /> Scan network
        </Button>
      </div>
      <TextField label="MAC address" placeholder="aa:bb:cc:dd:ee:ff" autoComplete="off" spellCheck={false} info="Needed to wake the PC. Detect reads it from the network, the PC must be on for that." {...s.text("mac", "mac")} />
      <div className="flex flex-col gap-3">
        <div>
          <Button onClick={() => void s.detect()} disabled={s.busy || !s.valid("ip")}>
            <Search className="size-4" /> Detect MAC
          </Button>
        </div>
        <JobMessage job={s.jobOf("detect")} />
      </div>
      <ScanModal open={s.scanOpen} job={s.jobOf("scan")} onPick={s.pick} onClose={s.closeScan} />
    </>
  );
}
