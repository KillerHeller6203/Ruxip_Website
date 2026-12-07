import { Hero } from "@/components/home/hero";
import { Commands } from "@/components/home/commands";
import { Steps } from "@/components/home/steps";
import { Bento } from "@/components/home/bento";
import { Stats } from "@/components/home/stats";
import { Safety } from "@/components/home/safety";
import { PricingCards } from "@/components/pricing-cards";
import { Faq } from "@/components/faq";
import { FinalCta } from "@/components/cta";
import { Reveal } from "@/components/motion";

export default function Home() {
  return (
    <>
      <Hero />
      <Commands />
      <Steps />
      <Bento />
      <Stats />
      <Safety />
      <section className="section">
        <div className="container-x">
          <Reveal className="mx-auto max-w-2xl text-center">
            <p className="t-eyebrow">Pricing</p>
            <h2 className="t-h1 mt-4">Free to start. <span className="text-fg-3">Pro when you live in it.</span></h2>
          </Reveal>
          <div className="mt-12"><PricingCards /></div>
        </div>
      </section>
      <section className="section pt-0">
        <div className="container-x grid gap-10 lg:grid-cols-12">
          <div className="lg:col-span-4">
            <p className="t-eyebrow">Questions</p>
            <h2 className="t-h2 mt-4">Good to know</h2>
            <p className="t-body mt-4">Can't find it? Email <a className="text-leaf underline underline-offset-4" href="mailto:support.ruxip.app@gmail.com">support.ruxip.app@gmail.com</a>.</p>
          </div>
          <div className="lg:col-span-8"><Faq /></div>
        </div>
      </section>
      <FinalCta />
    </>
  );
}
