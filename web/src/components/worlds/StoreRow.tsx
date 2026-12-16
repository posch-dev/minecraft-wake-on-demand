import { ExternalLink, Package } from "lucide-react";
import { useState, type ReactNode } from "react";

// icon of a project, a block while it has none or does not load
function PackIcon({ url }: { url?: string }) {
  const [broken, setBroken] = useState(false);
  return url && !broken ? <img src={url} alt="" loading="lazy" referrerPolicy="no-referrer" onError={() => setBroken(true)} className="edge size-12 shrink-0 bg-ground object-cover" /> : <Package className="edge size-12 shrink-0 bg-ground p-3 text-muted" />;
}

// icon, title with link to Modrinth, small print and the row's button; the error of its action below
export function StoreRow({ icon, title, href, small, children, action, error }: { icon?: string; title: string; href?: string; small: ReactNode; children?: ReactNode; action: ReactNode; error?: string }) {
  return (
    <li className="py-3 not-last:border-b not-last:border-line">
      <div className="flex items-center gap-3">
        <PackIcon url={icon} />
        <span className="min-w-0 flex-1">
          <span className="flex items-center gap-1.5">
            <span className="truncate font-bold">{title}</span>
            {href && (
              <a href={href} target="_blank" rel="noopener noreferrer" aria-label={"Open " + title + " on Modrinth"} className="shrink-0 p-1 text-muted hover:text-ink focus-visible:outline-sky">
                <ExternalLink className="size-4" />
              </a>
            )}
          </span>
          <span className="block text-xs text-muted">{small}</span>
          {children}
        </span>
        {action}
      </div>
      {error && (
        <p role="alert" className="mt-1 text-sm font-bold text-blood">
          {error}
        </p>
      )}
    </li>
  );
}
