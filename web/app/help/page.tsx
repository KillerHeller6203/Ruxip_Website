import type { Metadata } from "next";
import { PageHeader } from "@/components/page-header";
import { Faq, faqs } from "@/components/faq";
import { Reveal, Spotlight } from "@/components/motion";

export const metadata: Metadata = { title: "Help", description: "Answers to common Ruxip questions." };

const topics = [
  { title: "Getting started", items: [
    { q: "How do I install Ruxip?", a: "Download RuxipSetup.exe, open it, and follow the three short screens. It installs for your account only, so Windows won't ask for an administrator." },
    { q: "Windows says the app is unrecognised", a: "That's Windows SmartScreen being careful with new apps. Choose “More info”, then “Run anyway”." },
    { q: "How do I sign in?", a: "Click Sign in in Ruxip. Your browser opens; enter your email and the 6-digit code we send. That's it, no password to remember." },
  ]},
  { title: "Using Ruxip", items: [
    { q: "What can I ask for?", a: "Anything you'd normally do in Settings, File Explorer or Task Manager: “turn on night light at 10”, “tidy my Downloads”, “why is my PC slow?”, “eject my USB”." },
    { q: "How do I undo something?", a: "Click Undo under the result, or say “undo that”. Most changes can be undone; the plan tells you when one can't." },
    { q: "Can it work while I'm away?", a: "Yes. Ask for a schedule, like “clean temp files every Sunday at 9”, and it runs even if Ruxip is closed." },
  ]},
  { title: "Account and billing", items: [
    { q: "Where do I see my usage?", a: "In Ruxip under Settings → Usage, or on your account page on this site." },
    { q: "How do I delete my account?", a: "On your account page, choose Delete account. Your sign-in and plan are removed from our servers; your chats were only ever on your PC." },
  ]},
];

export default function HelpPage() {
  return (
    <>
      <PageHeader eyebrow="Help centre" title="How can we help?" lead="Quick answers to common questions. Still stuck? Use Get help inside Ruxip, or email support.ruxip.app@gmail.com." />
      <section className="pb-24">
        <div className="container-x grid gap-14 lg:grid-cols-12">
          <aside className="lg:col-span-3">
            <nav className="sticky top-24 space-y-1" aria-label="Help topics">
              {[...topics.map((t) => t.title), "Common questions"].map((t) => (
                <a key={t} href={`#${t.toLowerCase().replace(/\s+/g, "-")}`} className="block rounded-lg px-3 py-2 text-[14.5px] text-fg-2 hover:bg-white/[0.04] hover:text-fg">{t}</a>
              ))}
            </nav>
          </aside>
          <div className="space-y-16 lg:col-span-9">
            {topics.map((t) => (
              <section key={t.title} id={t.title.toLowerCase().replace(/\s+/g, "-")} className="scroll-mt-24">
                <Reveal><h2 className="t-h2 mb-6">{t.title}</h2></Reveal>
                <Faq items={t.items} />
              </section>
            ))}
            <section id="common-questions" className="scroll-mt-24">
              <Reveal><h2 className="t-h2 mb-6">Common questions</h2></Reveal>
              <Faq items={faqs} />
            </section>
            <Spotlight className="p-8">
              <h2 className="t-h3">Still need help?</h2>
              <p className="t-body mt-2">Open Ruxip, click your name, then Get help. You can attach what went wrong and we'll reply by email. Or write to <a href="mailto:support.ruxip.app@gmail.com" className="text-leaf underline underline-offset-4">support.ruxip.app@gmail.com</a>.</p>
            </Spotlight>
          </div>
        </div>
      </section>
    </>
  );
}
