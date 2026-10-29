"use client";

import { motion, useScroll, useTransform } from "motion/react";
import { useRef } from "react";
import { Check, Eye, Undo } from "../icons";

const steps = [
  { icon: Eye, title: "Ask in your words", body: "Type or speak, in any of 35 languages. “Make the text bigger.” “Clean up my desktop.” No menus to hunt through." },
  { icon: Check, title: "See the plan, then approve", body: "Ruxip shows exactly what it will do, how risky each step is, and asks before anything that changes your PC." },
  { icon: Undo, title: "Done — and undoable", body: "Most changes come with an Undo. Every action is written to a log on your PC, so you can always see what happened." },
];

export function Steps() {
  const ref = useRef<HTMLDivElement>(null);
  const { scrollYProgress } = useScroll({ target: ref, offset: ["start 75%", "end 55%"] });
  const line = useTransform(scrollYProgress, [0, 1], ["0%", "100%"]);

  return (
    <section id="how" className="section scroll-mt-16">
      <div className="container-x">
        <div className="max-w-2xl">
          <p className="t-eyebrow">How it works</p>
          <h2 className="t-h1 mt-4">Three steps. <span className="text-fg-3">You stay in charge of all of them.</span></h2>
        </div>

        <div ref={ref} className="relative mt-16 grid gap-6 md:grid-cols-3 md:gap-8">
          {/* the progress line that fills as you scroll */}
          <div className="absolute left-0 right-0 top-[27px] hidden h-px bg-line md:block" aria-hidden>
            <motion.div style={{ width: line }} className="h-full bg-gradient-to-r from-leaf-3 via-leaf to-leaf/0" />
          </div>
          {steps.map((s, i) => (
            <motion.div
              key={s.title}
              initial={{ opacity: 0, y: 30 }}
              whileInView={{ opacity: 1, y: 0 }}
              viewport={{ once: true, margin: "-100px" }}
              transition={{ duration: 0.8, delay: i * 0.12, ease: [0.16, 1, 0.3, 1] }}
              className="relative"
            >
              <div className="relative z-10 flex size-14 items-center justify-center rounded-2xl border border-line-2 bg-ink-2">
                <s.icon className="size-6 text-leaf" />
                <span className="absolute -right-2 -top-2 flex size-6 items-center justify-center rounded-full bg-ink font-mono text-[11px] text-fg-3 hairline">{i + 1}</span>
              </div>
              <h3 className="t-h3 mt-6">{s.title}</h3>
              <p className="t-body mt-2 max-w-[34ch]">{s.body}</p>
            </motion.div>
          ))}
        </div>
      </div>
    </section>
  );
}
