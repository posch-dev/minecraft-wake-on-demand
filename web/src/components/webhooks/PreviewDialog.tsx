import { useEffect, useState } from "react";

import { Modal } from "@/components/ui/modal";
import { api } from "@/lib/api";
import { SAMPLE_EVENTS, title, toHook, where, type Draft } from "@/lib/webhooks";

import { Message } from "./Message";

interface Sample {
  event: string;
  text: string | null;
}

export function PreviewDialog({ open, hooks, onClose }: { open: boolean; hooks: Draft[]; onClose: () => void }) {
  const [samples, setSamples] = useState<Sample[][] | null>(null);
  const active = hooks.filter((h) => h.enabled);
  const key = JSON.stringify(active);

  useEffect(() => {
    if (!open) return;
    let stale = false;
    const targets = (JSON.parse(key) as Draft[]).map((d) => ({ hook: toHook(d), events: SAMPLE_EVENTS(d.events) }));
    void Promise.all(
      targets.map((t) =>
        Promise.all(
          t.events.map((event) =>
            api.post<{ text: string }>("/webhooks/preview", { hook: t.hook, event }).then(
              (r) => ({ event, text: r.text }),
              () => ({ event, text: null }),
            ),
          ),
        ),
      ),
    ).then((s) => !stale && setSamples(s));
    return () => {
      stale = true;
      setSamples(null);
    };
  }, [open, key]);

  return (
    <Modal open={open} title="Preview webhooks" onClose={onClose} className="w-[min(40rem,calc(100vw-2rem))]">
      {active.length === 0 && <p className="text-sm text-muted">No active webhooks. Turn one on to see its messages.</p>}
      {active.length > 0 && !samples && <p className="text-sm text-muted">Loading...</p>}
      <ul className="flex flex-col gap-5">
        {samples &&
          active.map((h, i) => (
            <li key={i}>
              <h3 className="mb-2 flex flex-wrap items-baseline gap-x-3 font-bold">
                {title(h)}
                <span className="text-xs font-normal text-muted">{where(h)}</span>
              </h3>
              <div className="flex flex-col gap-2">
                {samples[i]?.map((s) => <Message key={s.event} format={h.format} text={s.text} />)}
              </div>
            </li>
          ))}
      </ul>
    </Modal>
  );
}
