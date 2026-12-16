import { Loader2 } from "lucide-react";

import type { Job } from "@/lib/setup";

// muted: the done text is a plain hint, not a success
export function JobMessage({ job, muted }: { job?: Job; muted?: boolean }) {
  if (!job) return null;
  if (job.running)
    return (
      <p role="status" className="flex items-center gap-2 text-sm text-amber">
        <Loader2 className="size-4 shrink-0 animate-spin motion-reduce:animate-none" /> {job.text}
      </p>
    );
  return job.error ? (
    <p role="alert" className="text-sm font-bold text-blood">
      {job.error}
    </p>
  ) : (
    <p role="status" className={muted ? "text-sm text-muted" : "text-sm font-bold text-grass-hi"}>
      {job.text}
    </p>
  );
}
