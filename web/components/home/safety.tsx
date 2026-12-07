"use client";

import { motion } from "motion/react";
import Link from "next/link";
import { Reveal, Spotlight } from "../motion";
import { Arrow, Check, Eye, History, Lock, Shield, Undo } from "../icons";

const points = [
  { icon: Eye, title: "Nothing happens unseen", body: "Anything that changes your PC shows up as a plan first. You approve it, or you don't." },
  { icon: Undo, title: "Undo for most changes", body: "Settings flip back, files come back, and before big changes Ruxip can make a Windows restore point." },
  { icon: Shield, title: "Money apps are off-limits", body: "Password managers, UPI and trading apps are never closed, changed or screenshotted. Add your own to the list." },
  { icon: Check, title: "Checks it really worked", body: "After a change, Ruxip reads the setting back and marks it verified, so \"done\" means done." },
  { icon: Lock, title: "Secrets stay on screen", body: "Wi-Fi passwords, keys and password-looking lines are shown to you only and never sent to the AI." },
  { icon: History, title: "A log you can read", body: "Every action is recorded on your PC, encrypted for your Windows account. Delete it whenever you like." },
];

export function Safety() {
  return (
    <section className="section relative overflow-hidden">
      <div className="pointer-events-none absolute left-1/2 top-1/2 -z-10 size-[900px] -translate-x-1/2 -translate-y-1/2 rounded-full bg-[radial-gradient(circle,rgba(44,201,149,0.10),transparent_60%)]" />
      <div className="container-x grid items-center gap-14 lg:grid-cols-12">
        <div className="lg:col-span-5">
          <Reveal>
            <p className="t-eyebrow">Safety</p>
            <h2 className="t-h1 mt-4">An assistant that <span className="serif-accent leaf-text">asks first.</span></h2>
            <p className="t-lead mt-5">Ruxip runs as you, with no hidden background tricks. When a task needs admin rights, Windows asks you first. It can only touch the folders you allow, and risky steps always wait for your yes.</p>
            <Link href="/safety" className="btn btn-ghost mt-8">How Ruxip keeps you safe <Arrow className="size-4" /></Link>
          </Reveal>
        </div>

        <div className="lg:col-span-7">
          <Reveal y={30}>
            <div className="relative mx-auto mb-8 flex size-44 items-center justify-center">
              {[0, 1, 2].map((r) => (
                <motion.span key={r} className="absolute inset-0 rounded-full border border-leaf/30"
                  // Fades in from nothing, grows, fades out — so the loop restarts while invisible
                  // instead of snapping back to a bright ring (that snap was the flash).
                  initial={{ scale: 0.6, opacity: 0 }}
                  animate={{ scale: [0.6, 1.6], opacity: [0, 0.7, 0] }}
                  transition={{ duration: 3.6, repeat: Infinity, delay: r * 1.2, ease: "easeOut", times: [0, 0.2, 1] }} />
              ))}
              <div className="relative flex size-24 items-center justify-center rounded-3xl border border-leaf/30 bg-ink-2 shadow-[0_0_60px_-10px_rgba(107,240,180,0.5)]">
                <Shield className="size-11 text-leaf" />
              </div>
            </div>
          </Reveal>
          <div className="grid gap-4 sm:grid-cols-2 auto-rows-fr">
            {points.map((p, i) => (
              <Reveal key={p.title} delay={i * 0.06} className="h-full">
                <Spotlight className="flex h-full flex-col p-5 sm:p-6">
                  <p.icon className="size-5 shrink-0 text-leaf" />
                  <h3 className="t-h3 mt-4">{p.title}</h3>
                  <p className="t-body mt-2 flex-1">{p.body}</p>
                </Spotlight>
              </Reveal>
            ))}
          </div>
        </div>
      </div>
    </section>
  );
}
