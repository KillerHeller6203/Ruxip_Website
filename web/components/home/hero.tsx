import Link from "next/link";
import { PetalField } from "../petal-field";
import { DemoWindow } from "../demo-window";
import { Reveal, Tilt, WordRise } from "../motion";
import { Arrow, WindowsIcon } from "../icons";

export function Hero() {
  return (
    <section className="relative isolate overflow-hidden pt-36 pb-24 md:pt-44">
      <PetalField className="absolute inset-0 -z-10 size-full" />
      {/* soft light behind the text so it always reads */}
      <div className="pointer-events-none absolute inset-x-0 top-0 -z-10 h-[720px] bg-[radial-gradient(60%_50%_at_50%_30%,rgba(9,9,11,0.55),transparent_70%)]" />
      <div className="pointer-events-none absolute inset-x-0 bottom-0 -z-10 h-40 bg-gradient-to-b from-transparent to-ink" />

      <div className="container-x flex flex-col items-center text-center">
        <Reveal y={10}>
          <Link href="/changelog" className="chip group gap-2 pr-2 hover:border-line-2 transition-colors">
            <span className="rounded-full bg-leaf/15 px-2 py-0.5 font-mono text-[10.5px] font-semibold tracking-wider text-leaf">NEW</span>
            <span className="sm:hidden">Reads errors on screen</span><span className="hidden sm:inline">Reads errors on your screen and explains them</span>
            <Arrow className="size-3.5 text-fg-3 transition-transform group-hover:translate-x-0.5" />
          </Link>
        </Reveal>

        <h1 className="t-display mt-7 max-w-[13ch]">
          <WordRise text="Your Windows," />
          <br />
          <WordRise text="handled." className="serif-accent leaf-text pr-[0.06em]" delay={0.18} />
        </h1>

        <Reveal delay={0.35} className="mt-6 max-w-[620px]">
          <p className="t-lead">
            Ruxip is a helper for your PC that understands plain words, in your own language. Ask it to fix the Wi-Fi, free up
            space or find last month&apos;s photos. It shows you every step first, and you can undo it after.
          </p>
        </Reveal>

        <Reveal delay={0.45} className="mt-9 flex flex-col items-center gap-3 sm:flex-row">
          <Link href="/download" className="btn btn-leaf h-12 px-6 text-[15px]">
            <WindowsIcon className="size-4" /> Download for Windows
          </Link>
          <Link href="/#how" className="btn btn-ghost h-12 px-6 text-[15px]">See how it works</Link>
        </Reveal>
        <Reveal delay={0.55}>
          <p className="mt-5 font-mono text-[12px] text-fg-3">Free to start · Try it without an account · Windows 10 & 11, older PCs too</p>
        </Reveal>

        <Reveal delay={0.65} y={40} className="mt-16 w-full max-w-[760px]">
          <Tilt max={4}><DemoWindow /></Tilt>
        </Reveal>
      </div>
    </section>
  );
}
