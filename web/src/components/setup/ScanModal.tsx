import { Modal } from "@/components/ui/modal";
import type { Hit, Job } from "@/lib/setup";

import { JobMessage } from "./JobMessage";

export function ScanModal({ open, job, onPick, onClose }: { open: boolean; job?: Job; onPick: (h: Hit) => void; onClose: () => void }) {
  return (
    <Modal open={open} title="Scan network" onClose={onClose}>
      <div className="mb-4">
        <JobMessage job={job} />
      </div>
      <ul className="flex flex-col gap-2">
        {job?.hits?.map((h) => (
          <li key={h.ip}>
            <button type="button" onClick={() => onPick(h)} className="edge w-full bg-ground px-3 py-2 text-left hover:bg-line">
              <span className="block truncate font-bold">{h.name || h.ip}</span>
              <span className="block font-mono text-sm tabular-nums text-muted">
                {h.ip} <span className="ml-3">{h.mac}</span>
              </span>
            </button>
          </li>
        ))}
      </ul>
    </Modal>
  );
}
