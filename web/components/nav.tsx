"use client";

import Link from "next/link";
import { useEffect, useState } from "react";
import { usePathname } from "next/navigation";
import { AnimatePresence, motion } from "motion/react";
import { Wordmark } from "./logo";
import { nav } from "@/lib/site";
import { WindowsIcon } from "./icons";

export function Nav() {
  const [scrolled, setScrolled] = useState(false);
  const [open, setOpen] = useState(false);
  const [signedIn, setSignedIn] = useState(false);
  const path = usePathname();

  useEffect(() => {
    fetch("/api/session").then((r) => r.json()).then((d) => setSignedIn(!!d.signedIn)).catch(() => {});
  }, [path]);

  useEffect(() => {
    const on = () => setScrolled(window.scrollY > 8);
    on();
    window.addEventListener("scroll", on, { passive: true });
    return () => window.removeEventListener("scroll", on);
  }, []);
  useEffect(() => setOpen(false), [path]);

  return (
    <header className="fixed inset-x-0 top-0 z-50">
      <div
        className={`transition-[background,border-color,backdrop-filter] duration-300 border-b ${
          scrolled || open ? "bg-ink/70 backdrop-blur-xl border-line" : "border-transparent"
        }`}
      >
        <nav className="container-x flex h-16 items-center justify-between gap-6" aria-label="Main">
          <Link href="/" aria-label="Ruxip home" className="shrink-0"><Wordmark /></Link>

          <ul className="hidden md:flex items-center gap-1">
            {nav.map((item) => {
              const active = item.href !== "/#features" && path.startsWith(item.href);
              return (
                <li key={item.href}>
                  <Link
                    href={item.href}
                    className={`relative inline-flex h-9 items-center rounded-full px-3.5 text-[14px] transition-colors ${
                      active ? "text-fg" : "text-fg-2 hover:text-fg"
                    }`}
                  >
                    {active && <motion.span layoutId="nav-pill" className="absolute inset-0 rounded-full bg-white/[0.06]" transition={{ type: "spring", bounce: 0.2, duration: 0.5 }} />}
                    <span className="relative">{item.label}</span>
                  </Link>
                </li>
              );
            })}
          </ul>

          <div className="hidden md:flex items-center gap-2">
            <Link href={signedIn ? "/account" : "/signin"} className="btn btn-sm text-fg-2 hover:text-fg">{signedIn ? "Account" : "Sign in"}</Link>
            <Link href="/download" className="btn btn-sm btn-primary"><WindowsIcon className="size-3.5" /> Download</Link>
          </div>

          <button
            className="md:hidden inline-flex size-10 items-center justify-center rounded-full hairline"
            aria-label={open ? "Close menu" : "Open menu"}
            aria-expanded={open}
            onClick={() => setOpen((v) => !v)}
          >
            <span className="relative block h-3 w-4">
              <span className={`absolute left-0 h-px w-4 bg-fg transition-all duration-300 ${open ? "top-1.5 rotate-45" : "top-0"}`} />
              <span className={`absolute left-0 h-px w-4 bg-fg transition-all duration-300 ${open ? "top-1.5 -rotate-45" : "top-3"}`} />
            </span>
          </button>
        </nav>

        <AnimatePresence>
          {open && (
            <motion.div
              initial={{ height: 0, opacity: 0 }}
              animate={{ height: "auto", opacity: 1 }}
              exit={{ height: 0, opacity: 0 }}
              transition={{ duration: 0.35, ease: [0.16, 1, 0.3, 1] }}
              className="md:hidden overflow-hidden"
            >
              <div className="container-x flex flex-col gap-1 pb-6 pt-2">
                {nav.map((item) => (
                  <Link key={item.href} href={item.href} className="py-3 text-[17px] text-fg-2 hover:text-fg border-b border-line">{item.label}</Link>
                ))}
                <div className="mt-4 flex gap-2">
                  <Link href={signedIn ? "/account" : "/signin"} className="btn btn-ghost flex-1">{signedIn ? "Account" : "Sign in"}</Link>
                  <Link href="/download" className="btn btn-primary flex-1">Download</Link>
                </div>
              </div>
            </motion.div>
          )}
        </AnimatePresence>
      </div>
    </header>
  );
}
