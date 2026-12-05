import type { Metadata } from "next";
import { Suspense } from "react";
import { AuthShell } from "@/components/auth-shell";
import { SignInClient } from "./sign-in-client";

export const metadata: Metadata = { title: "Sign in" };

export default function SignInPage() {
  return (
    <AuthShell title="Sign in to Ruxip" lead="Use your email. We'll send you a code, so there's no password to remember.">
      <Suspense><SignInClient /></Suspense>
      <p className="mt-6 text-center text-[12.5px] text-fg-3">By continuing you agree to the <a href="/terms" className="underline underline-offset-4">Terms</a> and <a href="/privacy" className="underline underline-offset-4">Privacy policy</a>.</p>
    </AuthShell>
  );
}
