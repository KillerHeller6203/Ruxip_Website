import type { Metadata } from "next";
import { PageHeader } from "@/components/page-header";

export const metadata: Metadata = { title: "Privacy", description: "How Ruxip handles your data." };

export default function PrivacyPage() {
  return (
    <>
      <PageHeader eyebrow="Legal" title="Privacy policy" lead="Last updated 5 December 2026. Written to be read, not skimmed past." />
      <section className="pb-24">
        <div className="container-x">
          <article className="prose-r max-w-[72ch]">
            <h2>The short version</h2>
            <ul>
              <li>Your chats, memory notes and activity log live on your PC, encrypted for your Windows account. We don't keep copies.</li>
              <li>To answer a request, Ruxip sends the request and the results it needs to the AI service. Passwords, keys and other secrets are never sent.</li>
              <li>Our servers keep your email, your plan, and how many AI replies you used today. That's it.</li>
              <li>We don't sell data and we don't show ads.</li>
            </ul>

            <h2>What we collect</h2>
            <h3>Account</h3>
            <p>Your email address, when you created your account, your plan and payment status. Payments are handled by Razorpay; we receive a payment reference, never your card or bank details.</p>
            <h3>Usage</h3>
            <p>A count of AI tokens used per day, so the daily allowance works. We don't store the content of your requests on our servers once they have been answered.</p>
            <h3>Crash reports (only if you allow it)</h3>
            <p>If you switch on crash reports, Ruxip sends the error and the Ruxip version. File paths and anything that looks like a secret are removed first.</p>

            <h2>What goes to the AI</h2>
            <p>Your request and the plain results needed to answer it, for example a setting's name or a list of file names. Ruxip uses a third-party AI provider to understand requests; they process this data only to give you an answer. If you use your own AI key, requests go straight to your provider.</p>
            <p>Never sent: passwords, Wi-Fi keys, PINs, clipboard history, environment variable values, hardware addresses, notification text, and messages you mark as private.</p>

            <h2>On your PC</h2>
            <p>Chats, the activity log and memory notes are stored in your Windows profile and encrypted with Windows' data protection for your account. You can delete them from Ruxip's Settings, or by uninstalling.</p>

            <h2>Your rights</h2>
            <p>Under India's Digital Personal Data Protection Act and similar laws you can ask to see, correct or delete your data. Delete your account from the account page, or email <a href="mailto:privacy@ruxip.app">privacy@ruxip.app</a> and we'll reply within 30 days.</p>

            <h2>Keeping data</h2>
            <p>Account data is kept while you have an account and deleted within 30 days after you delete it. Payment records are kept as long as tax law requires.</p>

            <h2>Cookies</h2>
            <p>This website uses one cookie to keep you signed in. No tracking or advertising cookies.</p>

            <h2>Changes</h2>
            <p>If we change this policy in a way that matters, we'll tell you in the app and by email before it takes effect.</p>

            <h2>Contact</h2>
            <p>Questions about privacy: <a href="mailto:privacy@ruxip.app">privacy@ruxip.app</a>.</p>
          </article>
        </div>
      </section>
    </>
  );
}
