import type { Metadata } from "next";
import { redirect } from "next/navigation";
import { getMe } from "@/lib/api";
import { inr } from "@/lib/site";
import { AccountActions, Upgrade } from "./account-client";

export const metadata: Metadata = { title: "Account", robots: { index: false } };

const date = (s: string) => new Date(s).toLocaleDateString("en-IN", { day: "numeric", month: "short", year: "numeric" });

export default async function AccountPage({ searchParams }: { searchParams: Promise<{ upgrade?: string }> }) {
  const me = await getMe();
  const { upgrade } = await searchParams;
  if (!me) redirect(`/signin?next=${encodeURIComponent(upgrade ? `/account?upgrade=${upgrade}` : "/account")}`);

  const pct = me.dailyLimit > 0 ? Math.min(100, Math.round((me.usedToday / me.dailyLimit) * 100)) : 0;
  const pro = me.plan === "pro";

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
            <p className="t-body mt-1">{pro && me.planUntil ? `Pro until ${date(me.planUntil)}. It won't renew by itself.` : "Everything Ruxip can do, with a daily allowance."}</p>
          </div>
          <div className="card p-7">
            <p className="t-eyebrow">Today</p>
            <p className="mt-3 text-[32px] font-semibold tracking-[-0.03em]">{pct}%</p>
            <p className="t-body mt-1">of today's allowance used · resets at 5:30 am IST</p>
            <div className="mt-5 h-2 overflow-hidden rounded-full bg-white/5">
              <div className="h-full rounded-full bg-gradient-to-r from-leaf-3 to-leaf" style={{ width: `${pct}%` }} />
            </div>
          </div>
        </div>

        <div className="mt-4"><Upgrade pro={pro} autoOpen={upgrade === "yearly" || upgrade === "monthly" ? upgrade : null} /></div>

        {me.payments.length > 0 && (
          <div className="card mt-4 overflow-hidden">
            <p className="t-eyebrow px-7 pt-6">Payments</p>
            <table className="mt-3 w-full text-left text-[14px]">
              <tbody>
                {me.payments.map((p) => (
                  <tr key={p.id} className="border-t border-line">
                    <td className="px-7 py-3.5 text-fg-2">{date(p.date)}</td>
                    <td className="px-7 py-3.5">Pro, {p.period === "yearly" ? "1 year" : "1 month"}</td>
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
