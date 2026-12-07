import type { Metadata } from "next";
import { PageHeader } from "@/components/page-header";

export const metadata: Metadata = { title: "Terms", description: "The terms for using Ruxip." };

export default function TermsPage() {
  return (
    <>
      <PageHeader eyebrow="Legal" title="Terms of service" lead="Last updated 5 December 2026." />
      <section className="pb-24">
        <div className="container-x">
          <article className="prose-r max-w-[72ch]">
            <h2>Using Ruxip</h2>
            <p>Ruxip is software that changes settings, files and apps on your Windows PC when you ask it to. You need to be at least 13 (or the age of digital consent where you live) and have the right to change the PC you use it on.</p>

            <h2>You stay in control</h2>
            <p>Ruxip shows a plan before changes and asks you to approve anything risky. You are responsible for what you approve. Keep backups of files that matter. Ruxip moves deleted files to the Recycle Bin, but some actions can't be undone and the plan will say so.</p>

            <h2>AI answers can be wrong</h2>
            <p>Ruxip uses AI to understand requests. It can misunderstand, so read plans before approving them. Don't rely on Ruxip for medical, legal or financial decisions.</p>

            <h2>Fair use</h2>
            <p>Don't use Ruxip to break the law, to access computers you don't have permission to use, or to get round the free daily credits or free tries (for example with many accounts). We may suspend accounts that do.</p>

            <h2>Plans and payment</h2>
            <ul>
              <li>Pro is paid for a month or a year at a time, in advance, in Indian rupees including GST. It does not renew automatically.</li>
              <li>When the time you paid for ends, your account goes back to Free. Nothing is deleted.</li>
              <li>Credit packs are paid once. Bought credits are used after the day's free (or Pro) credits and last a year from your latest purchase.</li>
              <li>If Pro or a credit pack isn't right for you, email us within 7 days of a payment for a full refund.</li>
              <li>We'll tell you at least 30 days before a price change for your plan.</li>
            </ul>

            <h2>The software</h2>
            <p>We grant you a personal, non-transferable licence to use Ruxip. Don't resell it, or reverse-engineer it to build a competing service.</p>

            <h2>Our service</h2>
            <p>We work to keep Ruxip's service running, but it may sometimes be unavailable. Ruxip is provided “as is”; to the extent the law allows, we aren't liable for indirect losses, and our total liability is limited to what you paid us in the last 12 months.</p>

            <h2>Ending</h2>
            <p>You can stop using Ruxip and delete your account at any time. We may end accounts that break these terms, after telling you why where we can.</p>

            <h2>Law</h2>
            <p>These terms are governed by the laws of India.</p>

            <h2>Contact</h2>
            <p><a href="mailto:support.ruxip.app@gmail.com">support.ruxip.app@gmail.com</a></p>
          </article>
        </div>
      </section>
    </>
  );
}
