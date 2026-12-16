import { RotateCw } from "lucide-react";

// once per card, not on every row
export function RestartNote({ text = "Applies after restart" }: { text?: string | null }) {
  if (!text) return null;
  return (
    <p className="-mt-2 mb-2 flex gap-1.5 text-xs text-muted">
      <RotateCw className="mt-px size-3.5 shrink-0" /> {text}
    </p>
  );
}
