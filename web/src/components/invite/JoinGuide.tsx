import { Card } from "@/components/ui/card";

export function JoinGuide({ inside, outside, version }: { inside?: string; outside?: string; version?: string }) {
  const main = outside ?? inside;
  return (
    <Card title="How to join" className="break-inside-avoid">
      <ol className="list-decimal space-y-2 pl-5 text-sm">
        <li>
          Start Minecraft{version ? <> <b className="tabular-nums">{version}</b></> : " (same version as the server)"}.
        </li>
        <li>
          Open <b>Multiplayer</b>, then <b>Add Server</b>.
        </li>
        <li>
          Type <b>{main ?? "the address above"}</b> as <b>Server Address</b>, then <b>Done</b>.
          {main && !outside && <span className="block text-muted">This one only works inside your network.</span>}
          {outside && inside && <span className="block text-muted">In the same network: <b className="text-ink">{inside}</b></span>}
        </li>
        <li>Pick the server in the list and press <b>Join Server</b>. If it is asleep, the first join wakes it: wait a minute and join again.</li>
      </ol>
    </Card>
  );
}
