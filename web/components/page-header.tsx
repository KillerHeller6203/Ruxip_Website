import { Reveal, WordRise } from "./motion";

/** The top of every inner page: same spacing, same type, so pages line up with each other. */
export function PageHeader({ eyebrow, title, lead, center = false }: { eyebrow: string; title: string; lead?: string; center?: boolean }) {
  return (
    <section className={`relative overflow-hidden pt-36 pb-12 md:pt-44 ${center ? "text-center" : ""}`}>
      <div className="pointer-events-none absolute inset-x-0 top-0 -z-10 h-[520px] bg-[radial-gradient(50%_60%_at_50%_0%,rgba(107,240,180,0.10),transparent_70%)]" />
      <div className={`container-x ${center ? "flex flex-col items-center" : ""}`}>
        <Reveal y={8}><p className="t-eyebrow">{eyebrow}</p></Reveal>
        <h1 className="t-h1 mt-4 max-w-[18ch]"><WordRise text={title} /></h1>
        {lead && <Reveal delay={0.2}><p className={`t-lead mt-5 max-w-[60ch] ${center ? "mx-auto" : ""}`}>{lead}</p></Reveal>}
      </div>
    </section>
  );
}
