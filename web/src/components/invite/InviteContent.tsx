import { ListPreview } from "@/components/look/ListPreview";
import { useInvite } from "@/lib/invite";
import { useDashboard } from "@/lib/live";
import { useLookPreview } from "@/lib/look";

import { InviteCard } from "./InviteCard";
import { JoinGuide } from "./JoinGuide";

// saved look, no edits: a stable object so the preview is asked once
const SAVED = {};

export function InviteContent() {
  const list = useInvite();
  const { view } = useDashboard();
  const { preview } = useLookPreview(SAVED, true);
  return (
    <div className="grid grid-cols-1 items-start gap-4 lg:grid-cols-2">
      <InviteCard list={list} />
      <JoinGuide inside={list?.[0]?.address} outside={list?.[1]?.address} version={view?.status?.version} />
      <ListPreview preview={preview} values={SAVED} max={view?.max_players} title="In their server list" className="lg:col-span-2" />
    </div>
  );
}
