import { Globe } from "lucide-react";

// pages that need a world show this; the link opens New world on the Worlds page
export function NoWorldNotice() {
  return (
    <p role="status" className="edge mx-auto mb-4 flex max-w-5xl items-center gap-3 border-amber bg-panel p-4 text-sm font-bold text-amber sm:mb-6">
      <Globe aria-hidden className="size-5 shrink-0" />
      <span>
        No world yet.{" "}
        <a href="#/world?new" className="underline">
          Create one
        </a>{" "}
        to use the server.
      </span>
    </p>
  );
}
