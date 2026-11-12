"use client";

import { AnimatePresence, motion } from "motion/react";
import { useRef, useState } from "react";
import { Arrow } from "./icons";

const ease = [0.16, 1, 0.3, 1] as const;

/** Email, then a 6-digit code. No passwords to forget. */
export function SignInForm({ onDone, cta = "Continue" }: { onDone: (email: string) => void; cta?: string }) {
  const [step, setStep] = useState<"email" | "code">("email");
  const [email, setEmail] = useState("");
  const [digits, setDigits] = useState<string[]>(Array(6).fill(""));
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const boxes = useRef<(HTMLInputElement | null)[]>([]);

  async function post(url: string, body: unknown) {
    const res = await fetch(url, { method: "POST", headers: { "Content-Type": "application/json" }, body: JSON.stringify(body) });
    const data = await res.json().catch(() => ({}));
    if (!res.ok) throw new Error(data.error ?? "Something went wrong.");
    return data;
  }

  async function sendCode(e?: React.FormEvent) {
    e?.preventDefault();
    setBusy(true); setError(null);
    try {
      await post("/api/auth/start", { email });
      setStep("code"); setDigits(Array(6).fill(""));
      setTimeout(() => boxes.current[0]?.focus(), 350);
    } catch (err) { setError((err as Error).message); } finally { setBusy(false); }
  }

  async function verify(code: string) {
    setBusy(true); setError(null);
    try { await post("/api/auth/verify", { email, code }); onDone(email); }
    catch (err) { setError((err as Error).message); setDigits(Array(6).fill("")); boxes.current[0]?.focus(); }
    finally { setBusy(false); }
  }

  function setDigit(i: number, v: string) {
    const clean = v.replace(/\D/g, "");
    if (clean.length > 1) {                       // pasted the whole code
      const next = clean.slice(0, 6).split("").concat(Array(6).fill("")).slice(0, 6);
      setDigits(next);
      if (clean.length >= 6) verify(clean.slice(0, 6)); else boxes.current[Math.min(clean.length, 5)]?.focus();
      return;
    }
    const next = [...digits]; next[i] = clean; setDigits(next);
    if (clean && i < 5) boxes.current[i + 1]?.focus();
    if (next.every((d) => d)) verify(next.join(""));
  }

  return (
    <div className="relative">
      <AnimatePresence mode="wait" initial={false}>
        {step === "email" ? (
          <motion.form key="email" onSubmit={sendCode} initial={{ opacity: 0, x: -16 }} animate={{ opacity: 1, x: 0 }} exit={{ opacity: 0, x: -16 }} transition={{ duration: 0.35, ease }} className="space-y-3">
            <label htmlFor="email" className="block text-[13.5px] text-fg-2">Email</label>
            <input id="email" type="email" required autoComplete="email" autoFocus value={email} onChange={(e) => setEmail(e.target.value)} placeholder="you@example.com" className="input" />
            <button disabled={busy} className="btn btn-primary w-full h-12 disabled:opacity-60">{busy ? <Spinner /> : <>{cta} <Arrow className="size-4" /></>}</button>
          </motion.form>
        ) : (
          <motion.div key="code" initial={{ opacity: 0, x: 16 }} animate={{ opacity: 1, x: 0 }} exit={{ opacity: 0, x: 16 }} transition={{ duration: 0.35, ease }}>
            <p className="text-[14px] text-fg-2">We sent a 6-digit code to <span className="text-fg">{email}</span>.</p>
            <div className="mt-5 flex justify-between gap-2" role="group" aria-label="6-digit code">
              {digits.map((d, i) => (
                <input key={i} ref={(el) => { boxes.current[i] = el; }} value={d} inputMode="numeric" autoComplete={i === 0 ? "one-time-code" : "off"} maxLength={6}
                  aria-label={`Digit ${i + 1}`}
                  onChange={(e) => setDigit(i, e.target.value)}
                  onKeyDown={(e) => { if (e.key === "Backspace" && !d && i > 0) boxes.current[i - 1]?.focus(); }}
                  className="input h-14 w-full px-0 text-center font-mono text-[22px]" />
              ))}
            </div>
            <div className="mt-5 flex items-center justify-between text-[13.5px]">
              <button onClick={() => { setStep("email"); setError(null); }} className="text-fg-3 hover:text-fg">← Different email</button>
              <button onClick={() => sendCode()} disabled={busy} className="text-leaf hover:underline underline-offset-4 disabled:opacity-50">Send a new code</button>
            </div>
            {busy && <div className="mt-4 flex justify-center"><Spinner /></div>}
          </motion.div>
        )}
      </AnimatePresence>
      <AnimatePresence>
        {error && (
          <motion.p initial={{ opacity: 0, y: -4 }} animate={{ opacity: 1, y: 0 }} exit={{ opacity: 0 }} role="alert" className="mt-4 rounded-xl border border-rose/30 bg-rose/[0.06] px-4 py-3 text-[13.5px] text-rose">{error}</motion.p>
        )}
      </AnimatePresence>
    </div>
  );
}

export function Spinner() {
  return <span className="inline-block size-4 animate-spin rounded-full border-2 border-current/30 border-t-current" aria-label="Working" />;
}
