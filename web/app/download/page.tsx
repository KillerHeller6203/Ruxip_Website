import type { Metadata } from "next";
import Link from "next/link";
import { site } from "@/lib/site";
import { PageHeader } from "@/components/page-header";
import { Reveal, Spotlight } from "@/components/motion";
import { Check, WindowsIcon } from "@/components/icons";
import { DownloadButton } from "./download-button";

export const metadata: Metadata = { title: "Download", description: "Download Ruxip for Windows 10 and 11." };

// The installer's SHA256, set as NEXT_PUBLIC_DOWNLOAD_SHA256 when a version is published. Shown only when set.
const sha256 = process.env.NEXT_PUBLIC_DOWNLOAD_SHA256?.trim().toLowerCase() || "";

const steps = [
  ["Run the installer", "Open RuxipSetup.exe. It installs for your account only, with no admin prompt."],
  ["Choose your folders", "Pick which folders Ruxip may work in. You can change this any time in Settings."],
  ["Try it, then sign in", "Make a few requests without an account. Then sign in with your email (free) for free credits every day."],
  ["Ask for something", "Try “turn on dark mode” or “what's using my battery?”. You'll see the plan before anything runs."],
] as const;

export default function DownloadPage() {
  return (
    <>
      <PageHeader eyebrow="Download" title="Get Ruxip for Windows" lead="Free to download. Installs in under a minute, for your account only." center />
      <section className="pb-24">
        <div className="container-x">
          <Reveal>
            <div className="card beam mx-auto flex max-w-3xl flex-col items-center gap-8 p-10 text-center md:p-14">
              <div className="flex size-20 items-center justify-center rounded-3xl border border-line-2 bg-ink-2"><WindowsIcon className="size-9 text-fg" /></div>
              <div>
                <h2 className="t-h2">Ruxip for Windows</h2>
                <p className="mt-2 font-mono text-[13px] text-fg-3">Version {site.download.version} · {site.download.size} · 64-bit</p>
                {sha256 && (
                  <p className="mx-auto mt-3 max-w-md break-all font-mono text-[11.5px] text-fg-3">
                    SHA256 {sha256}
                    <span className="mt-1 block text-fg-3/80">Check it in PowerShell: Get-FileHash RuxipSetup.exe</span>
                  </p>
                )}
              </div>
              <DownloadButton url={site.download.url} />
              <ul className="mx-auto grid w-full max-w-sm gap-2.5 text-left">
                {site.download.requirements.map((r) => (
                  <li key={r} className="flex gap-2 text-[13.5px] text-fg-2"><Check className="mt-0.5 size-4 shrink-0 text-leaf" />{r}</li>
                ))}
              </ul>
            </div>
          </Reveal>

          <div className="mx-auto mt-20 max-w-5xl">
            <Reveal><h2 className="t-h2 text-center">After you download</h2></Reveal>
            <div className="mt-10 grid gap-4 md:grid-cols-4">
              {steps.map(([t, b], i) => (
                <Reveal key={t} delay={i * 0.06}>
                  <Spotlight className="h-full p-6">
                    <span className="font-mono text-[12px] text-leaf">0{i + 1}</span>
                    <h3 className="t-h3 mt-3">{t}</h3>
                    <p className="t-body mt-2">{b}</p>
                  </Spotlight>
                </Reveal>
              ))}
            </div>
            <p className="t-body mt-10 text-center">
              Windows SmartScreen may say the app is new. Choose <span className="kbd">More info</span> → <span className="kbd">Run anyway</span>. Questions? See <Link href="/help" className="text-leaf underline underline-offset-4">Help</Link>.
            </p>
          </div>
        </div>
      </section>
    </>
  );
}
