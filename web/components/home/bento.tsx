"use client";

import { AnimatePresence, motion } from "motion/react";
import { useEffect, useState, type ReactNode } from "react";
import { Spotlight, Reveal } from "../motion";
import { Apps, Clock, Folder, Globe, Mic, Scan, Sliders, Arrow } from "../icons";

function Card({ icon: Icon, title, body, children, className = "" }: { icon: (p: { className?: string }) => ReactNode; title: string; body: string; children: ReactNode; className?: string }) {
  return (
    <Spotlight className={`flex flex-col overflow-hidden p-6 md:p-7 ${className}`}>
      <div className="relative flex-1 min-h-[180px]">{children}</div>
      <div className="relative mt-6">
        <div className="flex items-center gap-2.5">
          <Icon className="size-[18px] text-leaf" />
          <h3 className="t-h3">{title}</h3>
        </div>
        <p className="t-body mt-2 max-w-[46ch]">{body}</p>
      </div>
    </Spotlight>
  );
}

function useTick(ms: number) {
  const [n, setN] = useState(0);
  useEffect(() => {
    if (window.matchMedia("(prefers-reduced-motion: reduce)").matches) return;
    const id = setInterval(() => setN((v) => v + 1), ms);
    return () => clearInterval(id);
  }, [ms]);
  return n;
}

function Toggles() {
  const n = useTick(1400);
  const rows = ["Dark mode", "Night light", "Bluetooth", "Do not disturb", "Battery saver"];
  return (
    <div className="mx-auto grid max-w-md gap-2">
      {rows.map((r, i) => {
        const on = ((n + i * 3) % 5) < 2 + (i % 2);
        return (
          <div key={r} className="flex items-center justify-between rounded-xl border border-line bg-white/[0.02] px-4 py-2.5">
            <span className="text-[13.5px] text-fg-2">{r}</span>
            <span className={`relative h-5 w-9 rounded-full transition-colors duration-500 ${on ? "bg-leaf" : "bg-white/10"}`}>
              <motion.span className="absolute top-0.5 size-4 rounded-full bg-white shadow" animate={{ left: on ? 18 : 2 }} transition={{ type: "spring", stiffness: 500, damping: 30 }} />
            </span>
          </div>
        );
      })}
    </div>
  );
}

function Languages() {
  const words = ["Hello", "নমস্কার", "नमस्ते", "வணக்கம்", "Hola", "こんにちは", "Bonjour", "Jambo", "안녕하세요", "Olá"];
  const n = useTick(1600);
  return (
    <div className="flex h-full items-center justify-center">
      <div className="relative h-16 w-full overflow-hidden text-center">
        <AnimatePresence mode="popLayout">
          <motion.p key={n} initial={{ y: 40, opacity: 0, filter: "blur(6px)" }} animate={{ y: 0, opacity: 1, filter: "blur(0px)" }} exit={{ y: -40, opacity: 0, filter: "blur(6px)" }}
            transition={{ duration: 0.6, ease: [0.16, 1, 0.3, 1] }} className="text-[44px] font-semibold tracking-[-0.03em] leaf-text">
            {words[n % words.length]}
          </motion.p>
        </AnimatePresence>
      </div>
    </div>
  );
}

function Files() {
  const n = useTick(2600);
  const sorted = n % 2 === 1;
  const items = ["pdf", "jpg", "zip", "png", "docx", "mp4", "xlsx", "jpg", "pdf"];
  const group = (e: string) => (["jpg", "png", "mp4"].includes(e) ? 0 : ["pdf", "docx", "xlsx"].includes(e) ? 1 : 2);
  const order = sorted ? [...items.keys()].sort((a, b) => group(items[a]) - group(items[b])) : [...items.keys()];
  return (
    <div className="grid grid-cols-3 gap-2">
      {order.map((k) => (
        <motion.div layout key={k} transition={{ type: "spring", bounce: 0.2, duration: 0.8 }}
          className={`flex h-11 items-center justify-center rounded-lg border font-mono text-[11.5px] ${sorted ? ["border-leaf/30 text-leaf", "border-amber/30 text-amber", "border-line-2 text-fg-2"][group(items[k])] : "border-line text-fg-3"}`}>
          .{items[k]}
        </motion.div>
      ))}
    </div>
  );
}

function Windows() {
  const n = useTick(1800);
  const layouts = [
    [{ x: "4%", y: "10%", w: "44%", h: "70%" }, { x: "52%", y: "10%", w: "44%", h: "70%" }],
    [{ x: "4%", y: "6%", w: "92%", h: "40%" }, { x: "4%", y: "52%", w: "92%", h: "40%" }],
    [{ x: "14%", y: "14%", w: "56%", h: "58%" }, { x: "30%", y: "30%", w: "56%", h: "58%" }],
  ];
  const l = layouts[n % layouts.length];
  return (
    <div className="relative h-[180px] rounded-xl border border-line bg-white/[0.015]">
      {l.map((r, i) => (
        <motion.div key={i} animate={{ left: r.x, top: r.y, width: r.w, height: r.h }} transition={{ type: "spring", bounce: 0.15, duration: 0.9 }}
          className={`absolute rounded-lg border ${i ? "border-leaf/40 bg-leaf/[0.06]" : "border-line-2 bg-white/[0.04]"}`}>
          <div className="flex h-4 items-center gap-1 border-b border-line px-1.5">
            <span className="size-1 rounded-full bg-fg-3" /><span className="size-1 rounded-full bg-fg-3" />
          </div>
        </motion.div>
      ))}
    </div>
  );
}

function Voice() {
  return (
    <div className="flex h-full items-center justify-center gap-1.5">
      {Array.from({ length: 22 }).map((_, i) => (
        <span key={i} className="w-1.5 rounded-full bg-gradient-to-t from-leaf-3 to-leaf"
          style={{ height: `${18 + Math.abs(Math.sin(i * 1.3)) * 70}px`, animation: `voice ${0.9 + (i % 5) * 0.17}s ease-in-out ${i * 0.05}s infinite alternate` }} />
      ))}
      <style>{`@keyframes voice { from { transform: scaleY(.25) } to { transform: scaleY(1) } }`}</style>
    </div>
  );
}

function Schedule() {
  return (
    <div className="flex h-full items-center justify-center">
      <div className="relative size-40">
        <svg viewBox="0 0 100 100" className="size-full -rotate-90">
          <circle cx="50" cy="50" r="44" fill="none" stroke="rgba(255,255,255,0.07)" strokeWidth="3" />
          <motion.circle cx="50" cy="50" r="44" fill="none" stroke="url(#sg)" strokeWidth="3" strokeLinecap="round"
            initial={{ pathLength: 0 }} whileInView={{ pathLength: 0.72 }} viewport={{ once: true }} transition={{ duration: 2.2, ease: [0.16, 1, 0.3, 1] }} />
          <defs><linearGradient id="sg"><stop offset="0" stopColor="#0e9a74" /><stop offset="1" stopColor="#6bf0b4" /></linearGradient></defs>
        </svg>
        <div className="absolute inset-0 flex flex-col items-center justify-center">
          <span className="font-mono text-[28px] font-medium tracking-tight">22:00</span>
          <span className="text-[12px] text-fg-3">night light on</span>
        </div>
      </div>
    </div>
  );
}

function Screen() {
  const lines = ["Error 0x80070005", "Access is denied.", "The installer couldn't write to", "C:\\Program Files\\App"];
  return (
    <div className="relative overflow-hidden rounded-xl border border-line bg-white/[0.02] p-5">
      {lines.map((l, i) => <p key={i} className={`font-mono text-[13px] leading-7 ${i ? "text-fg-3" : "text-rose"}`}>{l}</p>)}
      <div className="absolute inset-x-0 h-10 bg-gradient-to-b from-transparent via-leaf/25 to-transparent" style={{ animation: "scan 3.2s cubic-bezier(.6,0,.4,1) infinite" }} />
      <div className="mt-4 rounded-lg bg-leaf/[0.07] p-3 text-[13px] leading-relaxed text-fg-2 border border-leaf/20">
        <span className="text-leaf">Ruxip:</span> Windows blocked the installer from writing there. Run it again and choose “Yes” when Windows asks, or install it into your user folder.
      </div>
      <style>{`@keyframes scan { 0% { top: -40px } 70%, 100% { top: 130px } }`}</style>
    </div>
  );
}

function Phone() {
  const n = useTick(2200);
  const bubbles = [
    { from: "you", text: "set volume to 30" },
    { from: "bot", text: "Done on DESKTOP-HOME." },
    { from: "bot", text: "Approve closing Chrome?\nReply YES or NO." },
  ];
  const count = 1 + (n % bubbles.length);
  return (
    <div className="mx-auto flex w-full max-w-[280px] flex-col gap-2 rounded-2xl border border-line bg-white/[0.02] p-4">
      <div className="mb-1 flex items-center gap-2 text-[12px] text-fg-3">
        <span className="size-2 rounded-full bg-leaf" /> Telegram · your bot
      </div>
      {/* Every bubble is always in the layout, so the card never changes height; unseen ones are just transparent. */}
      {bubbles.map((b, i) => (
        <motion.div key={b.text} initial={false} animate={{ opacity: i < count ? 1 : 0, y: i < count ? 0 : 8 }}
          aria-hidden={i >= count}
          className={`max-w-[90%] rounded-2xl px-3 py-2 text-[13px] leading-snug whitespace-pre-line ${b.from === "you" ? "ml-auto bg-leaf/20 text-fg" : "bg-white/[0.05] text-fg-2"}`}>
          {b.text}
        </motion.div>
      ))}
      <div className="mt-1 flex items-center gap-1 text-[11px] text-fg-3">
        Same approvals as on the PC <Arrow className="size-3" />
      </div>
    </div>
  );
}

export function Bento() {
  return (
    <section id="features" className="section scroll-mt-16">
      <div className="container-x">
        <Reveal className="max-w-2xl">
          <p className="t-eyebrow">What it does</p>
          <h2 className="t-h1 mt-4">The things you'd search for, <span className="serif-accent leaf-text">done for you.</span></h2>
          <p className="t-lead mt-5">165 actions across settings, files, apps, windows, devices and the network, mostly without admin rights, and without digging through menus.</p>
        </Reveal>

        <div className="mt-14 grid gap-4 md:grid-cols-3">
          <Reveal className="md:col-span-2"><Card icon={Sliders} title="Settings in one sentence" body="Brightness, sound, Wi-Fi, Bluetooth, dark mode, power, the taskbar, the mouse. Over 120 settings, each read back after it's set and easy to undo." className="h-full"><Toggles /></Card></Reveal>
          <Reveal delay={0.05}><Card icon={Globe} title="Speaks your language" body="35 languages, including Bengali, Hindi, Tamil, Telugu, Marathi and Gujarati." className="h-full"><Languages /></Card></Reveal>
          <Reveal><Card icon={Folder} title="Files, tidied" body="Sort folders by type, find duplicates and big files, zip, rename, and bring things back from the Recycle Bin." className="h-full"><Files /></Card></Reveal>
          <Reveal delay={0.05}><Card icon={Apps} title="Apps and windows" body="Open, close and restart apps, snap windows to halves and quarters, move them between screens." className="h-full"><Windows /></Card></Reveal>
          <Reveal delay={0.1}><Card icon={Mic} title="Talk to it" body="Press the mic and speak. Ruxip answers out loud, and keeps listening until you're done." className="h-full"><Voice /></Card></Reveal>
          <Reveal><Card icon={Clock} title="On a schedule" body="“Night light at 10 pm.” “Clean temp files every Sunday.” Schedules run even after you quit Ruxip." className="h-full"><Schedule /></Card></Reveal>
          <Reveal delay={0.05} className="md:col-span-2"><Card icon={Scan} title="Reads your screen" body="“What does this error say?” Ruxip reads the window, explains it in plain words and suggests the fix. Anything that looks like a password stays on your screen." className="h-full"><Screen /></Card></Reveal>
          <Reveal className="md:col-span-3"><Card icon={Apps} title="Control from your phone (Telegram)" body="Make a free bot with @BotFather, paste the token once, then text Ruxip from your phone. Approvals still ask YES or NO — nothing auto-runs because it came from Telegram." className="h-full"><Phone /></Card></Reveal>
        </div>
      </div>
    </section>
  );
}
