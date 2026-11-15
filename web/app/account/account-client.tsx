"use client";

import { AnimatePresence, motion } from "motion/react";
import { useRouter } from "next/navigation";
import { useEffect, useState } from "react";
import { inr, plans } from "@/lib/site";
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

export function Upgrade({ pro, autoOpen }: { pro: boolean; autoOpen: "monthly" | "yearly" | null }) {
  const router = useRouter();
  const [busy, setBusy] = useState<string | null>(null);
  const [msg, setMsg] = useState<{ ok: boolean; text: string } | null>(null);
  const plan = plans.find((p) => p.id === "pro")!;

  async function buy(period: "monthly" | "yearly") {
    setBusy(period); setMsg(null);
    try {
      const res = await fetch("/api/billing/order", { method: "POST", headers: { "Content-Type": "application/json" }, body: JSON.stringify({ period }) });
      const order = await res.json();
      if (!res.ok) throw new Error(order.error);
      if (!(await loadCheckout())) throw new Error("Couldn't load the payment window. Check your connection.");
      const rzp = new window.Razorpay!({
        key: order.keyId, order_id: order.orderId, amount: order.amount, currency: order.currency,
        name: "Ruxip", description: period === "yearly" ? "Pro for 1 year" : "Pro for 1 month",
        prefill: { email: order.email }, theme: { color: "#2cc995" },
        handler: async (r: { razorpay_order_id: string; razorpay_payment_id: string; razorpay_signature: string }) => {
          const v = await fetch("/api/billing/verify", { method: "POST", headers: { "Content-Type": "application/json" },
            body: JSON.stringify({ orderId: r.razorpay_order_id, paymentId: r.razorpay_payment_id, signature: r.razorpay_signature }) });
          const out = await v.json().catch(() => ({}));
          setMsg(v.ok ? { ok: true, text: "Welcome to Pro. Your bigger allowance is active now." } : { ok: false, text: out.error ?? "We couldn't confirm the payment yet. If money left your account, it'll show up here within a few minutes." });
          router.refresh();
        },
        modal: { ondismiss: () => setBusy(null) },
      });
      rzp.on("payment.failed", () => setMsg({ ok: false, text: "The payment didn't go through. Nothing was charged." }));
      rzp.open();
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
          <p className="t-body mt-1">10× the daily allowance, faster replies at busy times, early features.</p>
        </div>
        <div className="flex flex-col gap-2 sm:flex-row">
          <button onClick={() => buy("monthly")} disabled={!!busy} className="btn btn-ghost min-w-[150px]">{busy === "monthly" ? <Spinner /> : `${inr(plan.monthly)} · 1 month`}</button>
          <button onClick={() => buy("yearly")} disabled={!!busy} className="btn btn-leaf min-w-[170px]">{busy === "yearly" ? <Spinner /> : `${inr(plan.yearly)} · 1 year`}</button>
        </div>
      </div>
      <AnimatePresence>
        {msg && (
          <motion.p initial={{ opacity: 0, y: -4 }} animate={{ opacity: 1, y: 0 }} exit={{ opacity: 0 }} role="status"
            className={`mt-5 rounded-xl border px-4 py-3 text-[13.5px] ${msg.ok ? "border-leaf/30 bg-leaf/[0.06] text-leaf" : "border-rose/30 bg-rose/[0.06] text-rose"}`}>{msg.text}</motion.p>
        )}
      </AnimatePresence>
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

  async function del() {
    setBusy(true); setError("");
    const res = await fetch("/api/me", { method: "DELETE" });
    if (!res.ok) { setError((await res.json().catch(() => ({}))).error ?? "That didn't work."); setBusy(false); return; }
    router.push("/"); router.refresh();
  }

  return (
    <div className="mt-12 flex flex-col gap-4 border-t border-line pt-8 sm:flex-row sm:items-center sm:justify-between">
      <button onClick={signOut} className="btn btn-ghost w-fit">Sign out</button>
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
