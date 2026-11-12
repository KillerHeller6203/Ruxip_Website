"use client";

import { useRouter, useSearchParams } from "next/navigation";
import { SignInForm } from "@/components/sign-in-form";

export function SignInClient() {
  const router = useRouter();
  const next = useSearchParams().get("next");
  // Only ever go back to a page on this site.
  const target = next && next.startsWith("/") && !next.startsWith("//") ? next : "/account";
  return <SignInForm onDone={() => { router.push(target); router.refresh(); }} />;
}
