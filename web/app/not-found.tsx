import Link from "next/link";
import { LogoMark } from "@/components/logo";

export default function NotFound() {
  return (
    <section className="flex min-h-[80dvh] flex-col items-center justify-center px-6 pt-24 text-center">
      <LogoMark size={48} className="animate-[spin_12s_linear_infinite]" />
      <p className="t-eyebrow mt-8">404</p>
      <h1 className="t-h1 mt-3">This page wandered off.</h1>
      <p className="t-lead mt-4 max-w-md">Even Ruxip can't undo a missing page. Try the home page instead.</p>
      <Link href="/" className="btn btn-primary mt-8">Go home</Link>
    </section>
  );
}
