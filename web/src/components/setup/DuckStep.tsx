import { SwitchField } from "@/components/ui/switch-field";
import { TextField } from "@/components/ui/text-field";
import type { Setup } from "@/lib/useSetup";

// optional fixed name for the home connection; the fields are greyed out while it is off
export function DuckStep({ s }: { s: Setup }) {
  const on = s.draft.duck_dns_enabled;
  const why = on ? undefined : "Turn on DuckDNS first";
  return (
    <>
      <SwitchField label="Use DuckDNS" info="Gives your home a fixed name like example.duckdns.org, even when your internet address changes. Players join with that name. Skip this if you have another way." checked={on} onChange={(v) => s.setFlag("duck_dns_enabled", v)} />
      <TextField label="Subdomain" placeholder="example" autoComplete="off" autoCapitalize="off" spellCheck={false} hint={why ?? "Without .duckdns.org"} disabled={!on} {...s.text("duck_dns_domain", "domain")} />
      <TextField label="Token" type="password" autoComplete="off" hint={why ?? "From duckdns.org"} disabled={!on} {...s.text("duck_dns_token", "token")} />
    </>
  );
}
