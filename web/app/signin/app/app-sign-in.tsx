"use client";

import { motion } from "motion/react";
import { useSearchParams } from "next/navigation";
import { useState } from "react";
import { SignInForm, Spinner } from "@/components/sign-in-form";
import { Check } from "@/components/icons";

export function AppSignIn({ signedInAs }: { signedInAs: string | null }) {
  const q = useSearchParams();
  const redirect_uri = q.get("redirect_uri");
  const state = q.get("state");
  const [email, setEmail] = useState(signedInAs);
  const [phase, setPhase] = useState<"ready" | "sending" | "done" | "error">("ready");
  const [error, setError] = useState("");

  if (!redirect_uri || !state)
    return <p className="text-[14px] text-fg-2">This link is incomplete. Click <b>Sign in</b> in the Ruxip app again.</p>;

  async function approve() {
    setPhase("sending");
    const res = await fetch("/api/auth/app-approve", { method: "POST", headers: { "Content-Type": "application/json" }, body: JSON.stringify({ redirect_uri, state }) });
    const data = await res.json().catch(() => ({}));
    if (!res.ok) { setError(data.error ?? "That didn't work."); setPhase("error"); return; }
    setPhase("done");
    // Hands the one-time code to the app, which is listening on this PC only.
    window.location.href = data.redirect;
  }

  if (!email) return <SignInForm cta="Send code" onDone={(e) => { setEmail(e); }} />;

  if (phase === "done")
    return (
      <motion.div initial={{ opacity: 0, scale: 0.96 }} animate={{ opacity: 1, scale: 1 }} className="text-center">
        <span className="mx-auto flex size-12 items-center justify-center rounded-full bg-leaf text-ink"><Check className="size-6" /></span>
        <p className="mt-4 text-[16px] font-medium">You're signed in</p>
        <p className="t-body mt-1">Go back to Ruxip. You can close this tab.</p>
      </motion.div>
    );

  return (
    <div className="space-y-4">
      <p className="text-[14px] text-fg-2">Signed in as <span className="text-fg">{email}</span>.</p>
      <button onClick={approve} disabled={phase === "sending"} className="btn btn-leaf h-12 w-full">
        {phase === "sending" ? <Spinner /> : "Continue to the Ruxip app"}
      </button>
      {phase === "error" && <p role="alert" className="rounded-xl border border-rose/30 bg-rose/[0.06] px-4 py-3 text-[13.5px] text-rose">{error}</p>}
      <button onClick={async () => { await fetch("/api/auth/signout", { method: "POST" }); setEmail(null); }} className="w-full text-center text-[13px] text-fg-3 hover:text-fg">Use a different account</button>
    </div>
  );
}
