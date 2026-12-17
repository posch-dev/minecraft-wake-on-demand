import { DownCard } from "@/components/dashboard/DownCard";
import { HistoryCard } from "@/components/dashboard/HistoryCard";
import { PerformanceCard } from "@/components/dashboard/PerformanceCard";
import { PlayersCard } from "@/components/dashboard/PlayersCard";
import { RecentCard } from "@/components/dashboard/RecentCard";
import { SessionCard } from "@/components/dashboard/SessionCard";
import { StateCard } from "@/components/dashboard/StateCard";
import { useDashboard } from "@/lib/live";
import { useNow } from "@/lib/useNow";

export function Dashboard() {
  const { view, live } = useDashboard();
  const now = useNow();
  if (!view) return <p className="text-center text-sm text-muted">{live ? "Loading..." : "Connecting..."}</p>;
  if (view.layout === "Down") return <div className="mx-auto max-w-5xl"><DownCard view={view} /></div>;
  const online = view.layout === "Online";
  return (
    <div className="mx-auto flex max-w-5xl flex-col gap-4 sm:gap-6">
      <StateCard view={view} now={now} />
      <div className="grid gap-4 sm:gap-6 lg:grid-cols-5">
        {online ? (
          <>
            <PlayersCard view={view} now={now} className="lg:col-span-2" />
            <PerformanceCard view={view} className="lg:col-span-3" />
          </>
        ) : (
          <>
            <SessionCard view={view} now={now} className="lg:col-span-2" />
            <RecentCard view={view} now={now} className="lg:col-span-3" />
          </>
        )}
      </div>
      <HistoryCard />
      {online && <RecentCard view={view} now={now} />}
    </div>
  );
}
