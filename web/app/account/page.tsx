import type { Metadata } from "next";
import { redirect } from "next/navigation";
import { getMe } from "@/lib/api";
import { inr, packs } from "@/lib/site";
import { AccountActions, BuyCredits, Upgrade } from "./account-client";

export const metadata: Metadata = { title: "Account", robots: { index: false } };

const date = (s: string) => new Date(s).toLocaleDateString("en-IN", { day: "numeric", month: "short", year: "numeric" });

export default async function AccountPage({ searchParams }: { searchParams: Promise<{ upgrade?: string; pack?: string }> }) {
  const me = await getMe();
  const { upgrade, pack } = await searchParams;
  const wanted = packs.find((p) => p.id === pack)?.id ?? null;
  const back = upgrade ? `/account?upgrade=${upgrade}` : wanted ? `/account?pack=${wanted}` : "/account";
  if (!me) redirect(`/signin?next=${encodeURIComponent(back)}`);

  const used = Number(me.dailyCreditsUsed) || 0;
  const left = Math.max(0, Math.round((me.dailyCredits - used) * 10) / 10);
  const pct = me.dailyCredits > 0 ? Math.min(100, Math.round((left / me.dailyCredits) * 100)) : 0;
  const pro = me.plan === "pro";
  const bought = me.credits && me.credits !== "0";

  return (
    <section className="pt-32 pb-24 md:pt-40">
      <div className="container-x max-w-4xl">
        <p className="t-eyebrow">Account</p>
        <h1 className="t-h1 mt-4">Hi, {me.email.split("@")[0]}</h1>
        <p className="t-body mt-3">{me.email} · member since {date(me.createdAt)}</p>

        <div className="mt-12 grid gap-4 md:grid-cols-2">
          <div className={`card p-7 ${pro ? "beam" : ""}`}>
            <p className="t-eyebrow">Plan</p>
            <p className="mt-3 text-[32px] font-semibold tracking-[-0.03em]">{pro ? <span className="leaf-text">Pro</span> : "Free"}</p>
            <p className="t-body mt-1">{pro && me.planUntil ? `Pro until ${date(me.planUntil)}. It won't renew by itself.` : `Everything Ruxip can do, with ${me.dailyCredits} free credits every day.`}</p>
          </div>
          <div className="card p-7">
            <p className="t-eyebrow">Today</p>
            <p className="mt-3 text-[32px] font-semibold tracking-[-0.03em]">{left} <span className="text-[18px] font-normal text-fg-3">of {me.dailyCredits} credits left</span></p>
            <p className="t-body mt-1">{bought ? `Then your ${me.credits} bought credits` : "Free credits come back at 5:30 am IST"}{bought && me.creditsExpireAt ? `, valid until ${date(me.creditsExpireAt)}` : ""}</p>
            <div className="mt-5 h-2 overflow-hidden rounded-full bg-white/5">
              <div className="h-full rounded-full bg-gradient-to-r from-leaf-3 to-leaf" style={{ width: `${pct}%` }} />
            </div>
          </div>
        </div>

        <div className="mt-4"><BuyCredits autoOpen={wanted} /></div>
        <div className="mt-4"><Upgrade pro={pro} autoOpen={upgrade === "yearly" || upgrade === "monthly" ? upgrade : null} /></div>

        {me.payments.length > 0 && (
          <div className="card mt-4 overflow-hidden">
            <p className="t-eyebrow px-7 pt-6">Payments</p>
            <table className="mt-3 w-full text-left text-[14px]">
              <tbody>
                {me.payments.map((p) => (
                  <tr key={p.id} className="border-t border-line">
                    <td className="px-7 py-3.5 text-fg-2">{date(p.date)}</td>
                    <td className="px-7 py-3.5">{p.period === "credits" ? `${p.credits ?? ""} credits` : `Pro, ${p.period === "yearly" ? "1 year" : "1 month"}`}</td>
                    <td className="px-7 py-3.5 text-right font-mono">{inr(p.amount)}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}

        <AccountActions />
      </div>
    </section>
  );
}
