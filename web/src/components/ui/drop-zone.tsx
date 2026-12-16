import { Upload } from "lucide-react";
import type { ReactNode } from "react";
import { useDropzone } from "react-dropzone";

import { cn } from "@/lib/cn";

// drop files anywhere on it; while a file is dragged over the window a dashed box says what the drop does
export function DropZone({ onFiles, label, className, children }: { onFiles: (files: File[]) => void; label: string; className?: string; children: ReactNode }) {
  const { getRootProps, isDragActive } = useDropzone({ onDrop: (files) => onFiles(files), noClick: true, noKeyboard: true });
  return (
    <div {...getRootProps({ className: cn("min-h-full", className) })}>
      {children}
      {isDragActive && (
        <div aria-hidden className="pointer-events-none fixed inset-0 z-30 flex items-center justify-center bg-scrim p-6">
          <p className="flex flex-col items-center gap-3 border-[3px] border-dashed border-grass-hi bg-panel px-8 py-10 text-center text-sm font-bold">
            <Upload className="size-8 text-grass-hi" />
            {label}
          </p>
        </div>
      )}
    </div>
  );
}
