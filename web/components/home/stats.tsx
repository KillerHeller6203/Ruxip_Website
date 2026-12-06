import { site } from "@/lib/site";
import { CountUp, Reveal } from "../motion";

export function Stats() {
  return (
    <section className="border-y border-line">
      <div className="container-x grid divide-y divide-line md:grid-cols-3 md:divide-x md:divide-y-0">
        {site.stats.map((s, i) => (
          <Reveal key={s.label} delay={i * 0.08} className="px-2 py-12 md:px-10 md:first:pl-0">
            <p className="text-[64px] font-semibold leading-none tracking-[-0.05em] leaf-text"><CountUp to={Number(s.value)} />{"suffix" in s ? s.suffix : null}</p>
            <p className="t-body mt-3">{s.label}</p>
          </Reveal>
        ))}
      </div>
    </section>
  );
}
