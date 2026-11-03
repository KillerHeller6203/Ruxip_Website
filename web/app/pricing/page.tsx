import type { Metadata } from "next";
import { PageHeader } from "@/components/page-header";
import { PricingCards } from "@/components/pricing-cards";
import { Faq } from "@/components/faq";
import { FinalCta } from "@/components/cta";

export const metadata: Metadata = { title: "Pricing", description: "Ruxip is free to use. Pro gives you ten times the daily allowance." };

const compare: [string, string, string][] = [
  ["Every Ruxip action (settings, files, apps, devices)", "✓", "✓"],
  ["Approvals, Undo and the activity log", "✓", "✓"],
  ["Schedules, voice, memory, 35 languages", "✓", "✓"],
  ["AI replies per day", "Daily allowance", "10× the allowance"],
  ["Speed at busy times", "Standard", "Priority"],
  ["New features", "When released", "Early access"],
  ["Help", "Help centre", "Priority email"],
];

export default function PricingPage() {
  return (
    <>
      <PageHeader eyebrow="Pricing" title="Simple, honest pricing" lead="Everything Ruxip can do is in the free plan. Pro is for people who use it all day." center />
      <section className="pb-12"><div className="container-x"><PricingCards /></div></section>

      <section className="section pt-12">
        <div className="container-x">
          <h2 className="t-h2 text-center">Compare plans</h2>
          <div className="card mx-auto mt-10 max-w-4xl overflow-hidden">
            <table className="w-full text-left text-[14.5px]">
              <thead>
                <tr className="border-b border-line">
                  <th className="px-6 py-4 font-medium text-fg-3"> </th>
                  <th className="w-[22%] px-6 py-4 font-semibold">Free</th>
                  <th className="w-[22%] px-6 py-4 font-semibold text-leaf">Pro</th>
                </tr>
              </thead>
              <tbody>
                {compare.map(([f, a, b]) => (
                  <tr key={f} className="border-b border-line last:border-0">
                    <td className="px-6 py-4 text-fg-2">{f}</td>
                    <td className="px-6 py-4">{a === "✓" ? <span className="text-leaf">✓</span> : <span className="text-fg-2">{a}</span>}</td>
                    <td className="px-6 py-4">{b === "✓" ? <span className="text-leaf">✓</span> : <span className="text-fg">{b}</span>}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </div>
      </section>

      <section className="section pt-0">
        <div className="container-x max-w-3xl">
          <h2 className="t-h2 mb-8 text-center">Billing questions</h2>
          <Faq items={[
            { q: "How do I pay?", a: "UPI, debit and credit cards, and net banking, through Razorpay. We never see or store your card details." },
            { q: "Can I switch between monthly and yearly?", a: "Yes. Buy whichever you like when your time runs low; new time is added on to what you have left." },
            { q: "Do you offer refunds?", a: "If Pro isn't right for you, email us within 7 days of paying and we'll refund you in full." },
            { q: "Is GST included?", a: "Yes, prices include GST. You get a GST invoice by email for every payment." },
          ]} />
        </div>
      </section>
      <FinalCta />
    </>
  );
}
