"use client";

import { AnimatePresence, motion } from "motion/react";
import { useRouter } from "next/navigation";
import { useEffect, useState } from "react";
import { credits, inr, packs, plans, type Pack } from "@/lib/site";
import { Spinner } from "@/components/sign-in-form";

declare global {
  interface Window { Razorpay?: new (o: Record<string, unknown>) => { open: () => void; on: (e: string, f: (r: unknown) => void) => void } }
}

function loadCheckout() {
  return new Promise<boolean>((resolve) => {
    if (window.Razorpay) return resolve(true);
    const s = document.createElement("script");
    s.src = "https://checkout.razorpay.com/v1/checkout.js";
    s.onload = () => resolve(true);
    s.onerror = () => resolve(false);
    document.body.appendChild(s);
  });
}

type Msg = { ok: boolean; text: string } | null;

/**
 * One checkout, for Pro or a credit pack: the server makes the order (and sets the price), Razorpay
 * takes the payment, the server checks it. `done` is what to say once it's confirmed.
 */
async function checkout(body: object, description: string, done: string, say: (m: Msg) => void, after: () => void, closed: () => void) {
  const res = await fetch("/api/billing/order", { method: "POST", headers: { "Content-Type": "application/json" }, body: JSON.stringify(body) });
  const order = await res.json();
  if (!res.ok) throw new Error(order.error);
  if (!(await loadCheckout())) throw new Error("Couldn't load the payment window. Check your connection.");
  const rzp = new window.Razorpay!({
    key: order.keyId, order_id: order.orderId, amount: order.amount, currency: order.currency,
    name: "Ruxip", description,
    prefill: { email: order.email }, theme: { color: "#2cc995" },
    handler: async (r: { razorpay_order_id: string; razorpay_payment_id: string; razorpay_signature: string }) => {
      const v = await fetch("/api/billing/verify", { method: "POST", headers: { "Content-Type": "application/json" },
        body: JSON.stringify({ orderId: r.razorpay_order_id, paymentId: r.razorpay_payment_id, signature: r.razorpay_signature }) });
      const out = await v.json().catch(() => ({}));
      say(v.ok ? { ok: true, text: done } : { ok: false, text: out.error ?? "We couldn't confirm the payment yet. If money left your account, it'll show up here within a few minutes." });
      after();
    },
    modal: { ondismiss: closed },
  });
  rzp.on("payment.failed", () => say({ ok: false, text: "The payment didn't go through. Nothing was charged." }));
  rzp.open();
}

function Status({ msg }: { msg: Msg }) {
  return (
    <AnimatePresence>
      {msg && (
        <motion.p initial={{ opacity: 0, y: -4 }} animate={{ opacity: 1, y: 0 }} exit={{ opacity: 0 }} role="status"
          className={`mt-5 rounded-xl border px-4 py-3 text-[13.5px] ${msg.ok ? "border-leaf/30 bg-leaf/[0.06] text-leaf" : "border-rose/30 bg-rose/[0.06] text-rose"}`}>{msg.text}</motion.p>
      )}
    </AnimatePresence>
  );
}

/** Credit packs, bought once: for when the day's free credits aren't enough. */
export function BuyCredits({ autoOpen }: { autoOpen: Pack["id"] | null }) {
  const router = useRouter();
  const [busy, setBusy] = useState<string | null>(null);
  const [msg, setMsg] = useState<Msg>(null);

  async function buy(pack: Pack) {
    setBusy(pack.id); setMsg(null);
    try {
      await checkout({ pack: pack.id }, `${pack.credits} credits`, `${pack.credits} credits added. They're used once your free credits for the day run out.`,
        setMsg, () => router.refresh(), () => setBusy(null));
    } catch (e) {
      setMsg({ ok: false, text: (e as Error).message || "Something went wrong." });
    } finally {
      setBusy(null);
    }
  }

  useEffect(() => { const p = packs.find((x) => x.id === autoOpen); if (p) buy(p); }, []); // eslint-disable-line react-hooks/exhaustive-deps

  return (
    <div className="card p-7">
      <div className="flex flex-col gap-6 md:flex-row md:items-center md:justify-between">
        <div>
          <p className="text-[18px] font-semibold tracking-[-0.02em]">Add credits</p>
          <p className="t-body mt-1">Pay once, no subscription. A simple request is about {credits.perSimpleRequest} credits.</p>
        </div>
        <div className="flex flex-col gap-2 sm:flex-row">
          {packs.map((p) => (
            <button key={p.id} onClick={() => buy(p)} disabled={!!busy} className="btn btn-ghost min-w-[140px]">
              {busy === p.id ? <Spinner /> : `${p.credits} · ${inr(p.price)}`}
            </button>
          ))}
        </div>
      </div>
      <Status msg={msg} />
      <p className="mt-4 text-[12.5px] text-fg-3">Valid for a year. Pay with UPI, card or net banking through Razorpay.</p>
    </div>
  );
}

export function Upgrade({ pro, autoOpen }: { pro: boolean; autoOpen: "monthly" | "yearly" | null }) {
  const router = useRouter();
  const [busy, setBusy] = useState<string | null>(null);
  const [msg, setMsg] = useState<Msg>(null);
  const plan = plans.find((p) => p.id === "pro")!;

  async function buy(period: "monthly" | "yearly") {
    setBusy(period); setMsg(null);
    try {
      await checkout({ period }, period === "yearly" ? "Pro for 1 year" : "Pro for 1 month",
        `Welcome to Pro. Your ${credits.pro} credits a day are active now.`, setMsg, () => router.refresh(), () => setBusy(null));
    } catch (e) {
      setMsg({ ok: false, text: (e as Error).message || "Something went wrong." });
    } finally {
      setBusy(null);
    }
  }

  useEffect(() => { if (autoOpen && !pro) buy(autoOpen); }, []); // eslint-disable-line react-hooks/exhaustive-deps

  return (
    <div className="card p-7">
      <div className="flex flex-col gap-6 md:flex-row md:items-center md:justify-between">
        <div>
          <p className="text-[18px] font-semibold tracking-[-0.02em]">{pro ? "Add more Pro time" : "Upgrade to Pro"}</p>
          <p className="t-body mt-1">{credits.pro} credits every day instead of {credits.free}, priority help and early features.</p>
        </div>
        <div className="flex flex-col gap-2 sm:flex-row">
          <button onClick={() => buy("monthly")} disabled={!!busy} className="btn btn-ghost min-w-[150px]">{busy === "monthly" ? <Spinner /> : `${inr(plan.monthly)} · 1 month`}</button>
          <button onClick={() => buy("yearly")} disabled={!!busy} className="btn btn-leaf min-w-[170px]">{busy === "yearly" ? <Spinner /> : `${inr(plan.yearly)} · 1 year`}</button>
        </div>
      </div>
      <Status msg={msg} />
      <p className="mt-4 text-[12.5px] text-fg-3">Pay with UPI, card or net banking through Razorpay. No auto-renewal.</p>
    </div>
  );
}

export function AccountActions() {
  const router = useRouter();
  const [confirming, setConfirming] = useState(false);
  const [typed, setTyped] = useState("");
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");

  async function signOut() {
    await fetch("/api/auth/signout", { method: "POST" });
    router.push("/"); router.refresh();
  }

  async function signOutEverywhere() {
    if (!window.confirm("Sign out on every PC and browser? Ruxip on each PC will ask you to sign in again.")) return;
    setError("");
    const res = await fetch("/api/auth/signout-everywhere", { method: "POST" });
    if (!res.ok) { setError((await res.json().catch(() => ({}))).error ?? "That didn't work."); return; }
    router.push("/"); router.refresh();
  }

  async function del() {
    setBusy(true); setError("");
    const res = await fetch("/api/me", { method: "DELETE" });
    if (!res.ok) { setError((await res.json().catch(() => ({}))).error ?? "That didn't work."); setBusy(false); return; }
    router.push("/"); router.refresh();
  }

  return (
    <div className="mt-12 flex flex-col gap-4 border-t border-line pt-8 sm:flex-row sm:items-center sm:justify-between">
      <div className="flex flex-wrap items-center gap-2">
        <button onClick={signOut} className="btn btn-ghost w-fit">Sign out</button>
        <button onClick={signOutEverywhere} className="btn btn-ghost w-fit">Sign out everywhere</button>
        {error && !confirming && <p className="text-[13px] text-rose">{error}</p>}
      </div>
      <button onClick={() => setConfirming(true)} className="text-[14px] text-rose/80 hover:text-rose w-fit">Delete account</button>

      <AnimatePresence>
        {confirming && (
          <motion.div className="fixed inset-0 z-[70] flex items-center justify-center bg-black/60 p-6 backdrop-blur-sm" initial={{ opacity: 0 }} animate={{ opacity: 1 }} exit={{ opacity: 0 }} onClick={() => setConfirming(false)}>
            <motion.div role="dialog" aria-modal="true" aria-labelledby="del-title" initial={{ scale: 0.96, y: 10 }} animate={{ scale: 1, y: 0 }} exit={{ scale: 0.96, y: 10 }}
              onClick={(e) => e.stopPropagation()} className="card w-full max-w-md bg-ink-2 p-7">
              <h2 id="del-title" className="text-[20px] font-semibold tracking-[-0.02em]">Delete your account?</h2>
              <p className="t-body mt-2">Your sign-in, plan and usage are removed from our servers. Any Pro time left is lost. Chats on your PC aren't affected. This can't be undone.</p>
              <label className="mt-5 block text-[13px] text-fg-2" htmlFor="confirm">Type <span className="font-mono text-fg">delete</span> to confirm</label>
              <input id="confirm" className="input mt-2" value={typed} onChange={(e) => setTyped(e.target.value)} autoFocus />
              {error && <p className="mt-3 text-[13px] text-rose">{error}</p>}
              <div className="mt-6 flex justify-end gap-2">
                <button className="btn btn-ghost" onClick={() => setConfirming(false)}>Cancel</button>
                <button className="btn bg-rose text-ink hover:brightness-110 disabled:opacity-40" disabled={typed.trim().toLowerCase() !== "delete" || busy} onClick={del}>{busy ? <Spinner /> : "Delete account"}</button>
              </div>
            </motion.div>
          </motion.div>
        )}
      </AnimatePresence>
    </div>
  );
}
