import type { Metadata } from "next";
import { PageHeader } from "@/components/page-header";
import { Reveal, Spotlight } from "@/components/motion";
import { Eye, History, Lock, Shield, Undo, Folder } from "@/components/icons";
import { FinalCta } from "@/components/cta";

export const metadata: Metadata = { title: "Safety", description: "How Ruxip keeps your PC and your data safe." };

const levels = [
  { tag: "LOW", tone: "bg-leaf/15 text-leaf", title: "Runs straight away", body: "Reading things and small, easy-to-undo changes: checking the battery, turning on dark mode, opening a Settings page." },
  { tag: "MEDIUM", tone: "bg-amber/15 text-amber", title: "Asks first", body: "Changes you'd want to see before they happen: moving files, changing the screen, installing an app, a proxy." },
  { tag: "HIGH", tone: "bg-rose/15 text-rose", title: "Asks, and explains the risk", body: "Things that can't be fully undone: emptying the Recycle Bin, uninstalling, deleting for good." },
];

const blocks = [
  { icon: Folder, title: "Only the folders you allow", body: "At setup you choose where Ruxip may work. System folders, other people's files and Ruxip's own data are always off limits." },
  { icon: Shield, title: "Admin only when you say yes", body: "Ruxip runs as you. The few tasks that need an administrator (pausing updates, making a restore point) show the normal Windows prompt, and nothing happens unless you click Yes. It never tries to get round Windows." },
  { icon: Lock, title: "Secrets never leave your screen", body: "Wi-Fi passwords, product keys, clipboard history, environment values and lines that look like passwords are shown to you only. The AI never sees them." },
  { icon: History, title: "An encrypted activity log", body: "Every action is written to a log on your PC, encrypted for your Windows account. Look through it, filter it, delete it." },
  { icon: Undo, title: "Undo, and automatic revert", body: "Most changes come with Undo. Screen changes (resolution, rotation, HDR) go back by themselves after 15 seconds unless you keep them." },
  { icon: Eye, title: "Scripts are shown in full", body: "If Ruxip wants to run a PowerShell script, you see the whole script first. Scripts that download things are refused." },
];

export default function SafetyPage() {
  return (
    <>
      <PageHeader eyebrow="Safety" title="Built to ask before it acts" lead="Ruxip can change a lot on your PC. So it's built around one idea: you see it, you approve it, you can undo it." />

      <section className="pb-8">
        <div className="container-x">
          <Reveal><h2 className="t-h2">Every step has a risk level</h2></Reveal>
          <div className="mt-8 grid gap-4 md:grid-cols-3">
            {levels.map((l, i) => (
              <Reveal key={l.tag} delay={i * 0.06}>
                <Spotlight className="h-full p-7">
                  <span className={`rounded-md px-2 py-1 font-mono text-[11px] font-semibold ${l.tone}`}>{l.tag}</span>
                  <h3 className="t-h3 mt-5">{l.title}</h3>
                  <p className="t-body mt-2">{l.body}</p>
                </Spotlight>
              </Reveal>
            ))}
          </div>
        </div>
      </section>

      <section className="section">
        <div className="container-x grid gap-4 md:grid-cols-2 lg:grid-cols-3">
          {blocks.map((b, i) => (
            <Reveal key={b.title} delay={(i % 3) * 0.06}>
              <Spotlight className="h-full p-7">
                <b.icon className="size-6 text-leaf" />
                <h3 className="t-h3 mt-5">{b.title}</h3>
                <p className="t-body mt-2">{b.body}</p>
              </Spotlight>
            </Reveal>
          ))}
        </div>
      </section>

      <section className="pb-8">
        <div className="container-x">
          <Reveal>
            <div className="card grid gap-8 p-8 md:grid-cols-2 md:p-12">
              <div>
                <h2 className="t-h2">What goes to the AI</h2>
                <p className="t-body mt-4">Your request, and the plain results it needs to answer: a setting's name, a list of file names, a short error message. Chats are stored encrypted on your PC, not on our servers.</p>
              </div>
              <div>
                <h2 className="t-h2">What never does</h2>
                <ul className="mt-4 space-y-2 text-[15px] text-fg-2">
                  {["Passwords, keys and PINs", "Clipboard history", "Environment variable values", "Hardware (MAC) addresses", "Notification text", "Messages you mark as private"].map((x) => (
                    <li key={x} className="flex gap-3"><span className="mt-[9px] size-1.5 shrink-0 rounded-full bg-leaf" />{x}</li>
                  ))}
                </ul>
              </div>
            </div>
          </Reveal>
        </div>
      </section>
      <FinalCta />
    </>
  );
}
