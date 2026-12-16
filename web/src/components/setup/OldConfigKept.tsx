import { Button } from "@/components/ui/button";

// end of a setup that replaced a config: the path stays until the user goes on
export function OldConfigKept({ path }: { path: string }) {
  return (
    <>
      <h1 className="heading-pixel mb-6 text-base">Setup done</h1>
      <p className="mb-2">McWOD runs with the new config. The old one is kept at</p>
      <p className="edge mb-6 bg-ground p-3 font-mono text-sm [overflow-wrap:anywhere]">{path}</p>
      <Button kind="main" onClick={() => location.reload()} autoFocus>
        Open the dashboard
      </Button>
    </>
  );
}
