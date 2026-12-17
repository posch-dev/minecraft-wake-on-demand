export function Message({ format, text }: { format: string; text: string | null }) {
  if (text === null) return <p className="text-sm text-muted">This message could not be shown.</p>;
  if (format === "json") return <pre className="edge overflow-x-auto bg-ground p-3 font-mono text-xs whitespace-pre-wrap break-words">{text}</pre>;
  const discord = format === "discord";
  return (
    <div className={discord ? "flex gap-3 rounded-sm bg-[#313338] p-3 text-[#dbdee1]" : "edge bg-ground p-3"}>
      {discord && <span aria-hidden className="flex size-10 shrink-0 items-center justify-center rounded-full bg-grass font-bold text-on-solid">M</span>}
      <div className="min-w-0">
        <p className="text-sm font-bold">
          McWOD
          {discord && <span className="ml-2 rounded-sm bg-[#5865f2] px-1 text-[0.65rem] text-white">APP</span>}
        </p>
        <p className="text-sm break-words whitespace-pre-wrap">{text}</p>
      </div>
    </div>
  );
}
