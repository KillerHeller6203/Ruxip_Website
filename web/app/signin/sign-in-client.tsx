"use client";

import { useRouter, useSearchParams } from "next/navigation";
import { SignInForm } from "@/components/sign-in-form";
import { safeNext } from "@/lib/safe-next";

export function SignInClient() {
  const router = useRouter();
  const next = useSearchParams().get("next");
  // Only ever go back to a page on this site (checked when used, against the real origin).
  return <SignInForm onDone={() => { router.push(safeNext(next, window.location.origin)); router.refresh(); }} />;
}
