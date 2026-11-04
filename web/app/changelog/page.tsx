import type { Metadata } from "next";
import { PageHeader } from "@/components/page-header";
import { Reveal } from "@/components/motion";
import { changelog } from "@/lib/changelog";

export const metadata: Metadata = { title: "Changelog", description: "What's new in Ruxip." };

export default function ChangelogPage() {
  return (
    <>
      <PageHeader eyebrow="Changelog" title="What's new" lead="Every Ruxip release, in plain words." />
      <section className="pb-24">
        <div className="container-x">
          <ol className="relative">
            {changelog.map((e, i) => (
              <li key={e.version} className="grid gap-4 border-t border-line py-12 md:grid-cols-12 md:gap-8">
                <Reveal className="md:col-span-3">
                  <p className="font-mono text-[13px] text-fg-3">{e.date}</p>
                  <span className={`chip mt-3 font-mono text-[12px] ${i === 0 ? "border-leaf/30 text-leaf" : ""}`}>v{e.version}</span>
                </Reveal>
                <Reveal delay={0.05} className="md:col-span-9">
                  <h2 className="t-h2">{e.title}</h2>
                  <ul className="mt-6 space-y-3">
                    {e.items.map((it) => (
                      <li key={it} className="flex gap-3 text-[15.5px] leading-relaxed text-fg-2">
                        <span className="mt-[11px] size-1.5 shrink-0 rounded-full bg-leaf" />{it}
                      </li>
                    ))}
                  </ul>
                </Reveal>
              </li>
            ))}
          </ol>
        </div>
      </section>
    </>
  );
}
