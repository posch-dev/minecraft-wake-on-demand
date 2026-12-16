import { Check, Copy } from "lucide-react";
import { QRCodeSVG } from "qrcode.react";
import { useState } from "react";

import { Button } from "@/components/ui/button";
import { Card } from "@/components/ui/card";
import { InfoIcon } from "@/components/ui/info";
import { copyText } from "@/lib/clipboard";
import type { InviteAddress } from "@/lib/invite";

const COPIED_MS = 1500;

const WHO: Record<string, string> = {
  "Inside your network": "For friends on your Wi-Fi or LAN.",
  "Outside your network": "For friends on the internet.",
};
const IP_INFO = "A bare public IP can change. Your router must forward the port to this device. DuckDNS gives you a fixed name instead.";

function Entry({ item }: { item: InviteAddress }) {
  const [copied, setCopied] = useState(false);
  const [failed, setFailed] = useState(false);
  const copy = async () => {
    const ok = await copyText(item.address ?? "");
    setFailed(!ok);
    setCopied(ok);
    if (ok) setTimeout(() => setCopied(false), COPIED_MS);
  };
  return (
    <div className="flex flex-col items-start gap-3 sm:flex-row sm:items-center">
      {/* white behind the code: scanners need the contrast */}
      {item.address && <QRCodeSVG value={item.address} size={128} marginSize={2} className="size-32 shrink-0 bg-white" role="img" aria-label={`QR code for ${item.address}`} />}
      <div className="min-w-0">
        <p className="flex items-center gap-1 text-sm font-bold">
          {item.label}
          {item.public_ip && <InfoIcon about="the public IP" text={IP_INFO} />}
        </p>
        <p className="mb-2 text-xs text-muted">{WHO[item.label]}</p>
        {item.address ? (
          <>
            <p className="mb-2 break-all font-mono text-lg font-bold">{item.address}</p>
            <Button onClick={() => void copy()}>
              {copied ? <Check className="size-4" /> : <Copy className="size-4" />}
              {copied ? "Copied" : "Copy"}
            </Button>
          </>
        ) : (
          <p className="text-sm text-muted">{item.problem}</p>
        )}
        {failed && (
          <p role="alert" className="mt-2 text-sm font-bold text-blood">
            Could not copy. Select the address and copy it by hand.
          </p>
        )}
      </div>
    </div>
  );
}

export function InviteCard({ list }: { list: InviteAddress[] | null }) {
  return (
    <Card title="Address" className="break-inside-avoid">
      {list === null ? (
        <p className="text-sm text-muted">Loading...</p>
      ) : (
        <div className="flex flex-col gap-6">
          {list.map((a) => (
            <Entry key={a.label} item={a} />
          ))}
        </div>
      )}
    </Card>
  );
}
