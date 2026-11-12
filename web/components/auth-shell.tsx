import { LogoMark } from "./logo";

/** The frame around sign-in pages: dark, centred, with the mark glowing behind. */
export function AuthShell({ title, lead, children }: { title: string; lead: string; children: React.ReactNode }) {
  return (
    <section className="relative flex min-h-[calc(100dvh-80px)] items-center justify-center overflow-hidden px-6 pt-28 pb-16">
      <div className="pointer-events-none absolute left-1/2 top-[30%] -z-10 size-[700px] -translate-x-1/2 -translate-y-1/2 rounded-full bg-[radial-gradient(circle,rgba(44,201,149,0.13),transparent_60%)]" />
      <div className="w-full max-w-[400px]">
        <LogoMark size={44} className="mx-auto" />
        <h1 className="mt-6 text-center text-[30px] font-semibold tracking-[-0.03em]">{title}</h1>
        <p className="t-body mt-2 text-center">{lead}</p>
        <div className="card mt-8 p-6 sm:p-7">{children}</div>
      </div>
    </section>
  );
}
