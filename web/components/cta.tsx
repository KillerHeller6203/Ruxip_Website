import Link from "next/link";
import { LogoMark } from "./logo";
import { Reveal } from "./motion";
import { WindowsIcon } from "./icons";

export function FinalCta() {
  return (
    <section className="section">
      <div className="container-x">
        <Reveal>
          <div className="card beam relative overflow-hidden px-6 py-20 text-center md:px-16">
            <div className="pointer-events-none absolute inset-0 bg-[radial-gradient(70%_80%_at_50%_0%,rgba(107,240,180,0.14),transparent_70%)]" />
            <LogoMark size={56} className="relative mx-auto animate-[spin_24s_linear_infinite]" />
            <h2 className="t-h1 relative mx-auto mt-8 max-w-[16ch]">Stop searching Settings. <span className="serif-accent leaf-text">Just ask.</span></h2>
            <p className="t-lead relative mx-auto mt-5 max-w-xl">Free to download. Set up in under a minute. Undo anything you don't like.</p>
            <div className="relative mt-9 flex flex-col items-center justify-center gap-3 sm:flex-row">
              <Link href="/download" className="btn btn-leaf h-12 px-6 text-[15px]"><WindowsIcon className="size-4" /> Download for Windows</Link>
              <Link href="/pricing" className="btn btn-ghost h-12 px-6 text-[15px]">See pricing</Link>
            </div>
          </div>
        </Reveal>
      </div>
    </section>
  );
}
