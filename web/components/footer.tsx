import Link from "next/link";
import { Wordmark } from "./logo";
import { footer, site } from "@/lib/site";

export function Footer() {
  return (
    <footer className="relative mt-24 border-t border-line">
      <div className="container-x grid gap-12 py-16 md:grid-cols-12">
        <div className="md:col-span-6">
          <Wordmark />
          <p className="t-body mt-4 max-w-sm">{site.description}</p>
        </div>
        {footer.map((col) => (
          <div key={col.title} className="md:col-span-2">
            <p className="t-eyebrow">{col.title}</p>
            <ul className="mt-4 space-y-2.5">
              {col.links.map(([label, href]) => (
                <li key={label}><Link href={href} className="text-[14.5px] text-fg-2 hover:text-fg transition-colors">{label}</Link></li>
              ))}
            </ul>
          </div>
        ))}
      </div>

      {/* Giant wordmark, cut off by the page edge. */}
      <div className="container-x overflow-hidden select-none" aria-hidden>
        <p className="ghost-word text-center font-semibold tracking-[-0.06em] leading-[0.8] text-[clamp(96px,22vw,300px)] translate-y-[18%]">
          Ruxip
        </p>
      </div>

      <div className="border-t border-line">
        <div className="container-x flex flex-col gap-3 py-6 text-[13px] text-fg-3 md:flex-row md:items-center md:justify-between">
          <p>© {new Date().getFullYear()} Ruxip. All rights reserved.</p>
          <p className="font-mono">Windows 10 & 11 · v{site.download.version}</p>
        </div>
      </div>
    </footer>
  );
}
