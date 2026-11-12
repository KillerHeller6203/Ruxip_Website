import type { Metadata } from "next";
import { Suspense } from "react";
import { AuthShell } from "@/components/auth-shell";
import { getMe } from "@/lib/api";
import { AppSignIn } from "./app-sign-in";

export const metadata: Metadata = { title: "Sign in to the Ruxip app", robots: { index: false } };

export default async function AppSignInPage() {
  const me = await getMe();
  return (
    <AuthShell title="Sign in to the Ruxip app" lead="Ruxip on your PC is waiting. Sign in here and it will continue by itself.">
      <Suspense><AppSignIn signedInAs={me?.email ?? null} /></Suspense>
    </AuthShell>
  );
}
