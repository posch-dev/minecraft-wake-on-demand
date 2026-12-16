import { Check } from "lucide-react";

export function Installed() {
  return (
    <span className="flex h-11 items-center gap-1 px-2 text-sm font-bold text-grass-hi">
      <Check className="size-5" strokeWidth={3} /> Installed
    </span>
  );
}
