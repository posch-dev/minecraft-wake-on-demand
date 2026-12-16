import { RotateCw, ServerOff } from "lucide-react";

import { Button } from "@/components/ui/button";
import { Card } from "@/components/ui/card";
import { toneText, type Dashboard } from "@/lib/dashboard";
import { cn } from "@/lib/cn";

// McWOD itself does not answer: the one line and a way to look again
export function DownCard({ view }: { view: Dashboard }) {
  return (
    <Card>
      <div className="flex flex-col items-start gap-4">
        <p className={cn("heading-pixel flex items-center gap-3 text-xl", toneText[view.head.tone])}>
          <ServerOff className="size-6 shrink-0" /> {view.head.text.replace(/^[✗↻]\s/, "")}
        </p>
        {view.sub && <p className={cn("text-sm", toneText[view.sub.tone])}>{view.sub.text}</p>}
        <Button onClick={() => location.reload()}>
          <RotateCw className="size-4" /> Reload
        </Button>
      </div>
    </Card>
  );
}
