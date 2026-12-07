"use client";

import { AnimatePresence, motion } from "motion/react";
import { useState } from "react";
import { Plus } from "./icons";

export type QA = { q: string; a: string };

export const faqs: QA[] = [
  { q: "Does Ruxip need admin rights?", a: "Not to install or for everyday use: it runs as you. A few tasks, like pausing Windows updates or making a restore point, need an administrator. For those Windows shows its usual prompt, and nothing happens unless you click Yes." },
  { q: "What gets sent to the AI?", a: "Your request and the results it needs to answer, for example the name of a setting or a list of file names. Passwords, Wi-Fi keys, clipboard history and anything that looks like a secret are shown on your screen only and never sent. Private messages you mark as private are never saved." },
  { q: "Can it break my PC?", a: "Every change is shown first and risky steps wait for your approval. Most changes have an Undo, screen changes revert by themselves unless you keep them, and deleted files go to the Recycle Bin. Ruxip can only touch the folders you allow." },
  { q: "Which Windows versions work?", a: "Windows 10 (version 1809 or later) and Windows 11, on 64-bit PCs. Some features, like reading notifications, need Windows 11." },
  { q: "Does it work offline?", a: "Ruxip needs the internet to understand requests (the AI runs on our servers). Schedules you've already set up still run without a connection." },
  { q: "What's in the free plan?", a: "Everything Ruxip can do, with free credits every day. A simple request uses about 1–2 credits, and many everyday ones are done on your PC and use none. Need more? Buy a credit pack once, or go Pro for four times the daily credits." },
  { q: "Does Pro renew by itself?", a: "No. You pay for a month or a year at a time, and nothing is charged again unless you choose to. When it runs out you're back on Free, and nothing is deleted." },
  { q: "Can I try it before signing up?", a: "Yes. Ruxip gives you a few free tries on your PC without an account. After that, signing in only takes your email, is free, and gives you free credits every day." },
];

export function Faq({ items = faqs }: { items?: QA[] }) {
  const [open, setOpen] = useState<number | null>(0);
  return (
    <div className="divide-y divide-line border-y border-line">
      {items.map((f, i) => (
        <div key={f.q}>
          <button className="flex w-full items-center justify-between gap-6 py-5 text-left" aria-expanded={open === i} onClick={() => setOpen(open === i ? null : i)}>
            <span className="text-[16.5px] font-medium tracking-[-0.01em]">{f.q}</span>
            <motion.span animate={{ rotate: open === i ? 45 : 0 }} className="flex size-8 shrink-0 items-center justify-center rounded-full hairline text-fg-2"><Plus className="size-3.5" /></motion.span>
          </button>
          <AnimatePresence initial={false}>
            {open === i && (
              <motion.div initial={{ height: 0, opacity: 0 }} animate={{ height: "auto", opacity: 1 }} exit={{ height: 0, opacity: 0 }} transition={{ duration: 0.35, ease: [0.16, 1, 0.3, 1] }} className="overflow-hidden">
                <p className="t-body max-w-[70ch] pb-6">{f.a}</p>
              </motion.div>
            )}
          </AnimatePresence>
        </div>
      ))}
    </div>
  );
}
