"use client";

import Link from "next/link";
import { motion } from "motion/react";
import { useState } from "react";
import { credits, inr, packs, plans } from "@/lib/site";
import { Check } from "./icons";

export function PricingCards() {
  const [yearly, setYearly] = useState(true);
  return (
    <div>
      <div className="flex justify-center">
        <div className="relative inline-flex rounded-full border border-line-2 bg-white/[0.02] p-1" role="radiogroup" aria-label="Billing period">
          {[["Monthly", false], ["Yearly", true]].map(([label, val]) => (
            <button key={String(label)} role="radio" aria-checked={yearly === val} onClick={() => setYearly(val as boolean)}
              className={`relative z-10 h-9 rounded-full px-5 text-[14px] transition-colors ${yearly === val ? "text-ink" : "text-fg-2 hover:text-fg"}`}>
              {yearly === val && <motion.span layoutId="period" className="absolute inset-0 -z-10 rounded-full bg-fg" transition={{ type: "spring", bounce: 0.2, duration: 0.5 }} />}
              {label as string}{val && <span className={`ml-1.5 text-[12px] ${yearly ? "text-leaf-3" : "text-leaf"}`}>2 months free</span>}
            </button>
          ))}
        </div>
      </div>

      <div className="mx-auto mt-12 grid max-w-4xl gap-5 md:grid-cols-2">
        {plans.map((p) => {
          const price = yearly ? Math.round(p.yearly / 12) : p.monthly;
          return (
            <div key={p.id} className={`card ${p.highlight ? "beam bg-gradient-to-b from-leaf/[0.07] to-transparent" : ""} flex flex-col p-8`}>
              <div className="flex items-center justify-between">
                <h3 className="text-[22px] font-semibold tracking-[-0.02em]">{p.name}</h3>
                {p.highlight && <span className="chip h-7 border-leaf/30 text-[12px] text-leaf">Most popular</span>}
              </div>
              <p className="t-body mt-2">{p.blurb}</p>
              <div className="mt-8 flex items-baseline gap-2">
                <motion.span key={`${p.id}-${yearly}`} initial={{ opacity: 0, y: 8 }} animate={{ opacity: 1, y: 0 }} className="text-[52px] font-semibold leading-none tracking-[-0.04em]">{inr(price)}</motion.span>
                <span className="text-fg-3">/ month</span>
              </div>
              <p className="mt-2 h-5 text-[13px] text-fg-3">{p.monthly > 0 ? (yearly ? `${inr(p.yearly)} for a year · no auto-renewal` : "For one month · no auto-renewal") : "No card needed"}</p>
              <Link href={p.id === "free" ? "/download" : `/account?upgrade=${yearly ? "yearly" : "monthly"}`} className={`btn mt-8 ${p.highlight ? "btn-leaf" : "btn-ghost"}`}>{p.cta}</Link>
              <ul className="mt-8 space-y-3 border-t border-line pt-6">
                {p.features.map((f) => (
                  <li key={f} className="flex gap-3 text-[14.5px] text-fg-2"><Check className="mt-0.5 size-4 shrink-0 text-leaf" />{f}</li>
                ))}
              </ul>
            </div>
          );
        })}
      </div>
      <p className="mt-8 text-center text-[13px] text-fg-3">Prices in Indian rupees, including GST. Pay with UPI, cards or net banking.</p>
    </div>
  );
}

/** Credit packs: pay once, used after the day's free credits, valid for a year. */
export function PackCards() {
  const cheapest = Math.min(...packs.map((p) => p.price / p.credits));
  return (
    <div className="mx-auto max-w-4xl">
      <div className="grid gap-5 md:grid-cols-3">
        {packs.map((p) => (
          <div key={p.id} className="card flex flex-col p-7">
            <div className="flex items-center justify-between">
              <h3 className="text-[19px] font-semibold tracking-[-0.02em]">{p.credits.toLocaleString("en-IN")} credits</h3>
              {(p.note || p.price / p.credits === cheapest) && <span className="chip h-7 border-leaf/30 text-[12px] text-leaf">{p.note ?? "Best value"}</span>}
            </div>
            <p className="mt-6 text-[40px] font-semibold leading-none tracking-[-0.04em]">{inr(p.price)}</p>
            <p className="mt-2 text-[13px] text-fg-3">Pay once · about {Math.round(p.credits / 1.5).toLocaleString("en-IN")} simple requests · valid a year</p>
            <Link href={`/account?pack=${p.id}`} className="btn btn-ghost mt-7">Buy {p.credits} credits</Link>
          </div>
        ))}
      </div>
      <p className="mt-6 text-center text-[13px] text-fg-3">
        A simple request uses about {credits.perSimpleRequest} credits; bigger jobs, like reading a screenshot, use a few more.
        Bought credits are only used once the day&apos;s free credits run out.
      </p>
    </div>
  );
}
