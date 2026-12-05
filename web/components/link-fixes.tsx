"use client";

import { useEffect } from "react";
import { usePathname } from "next/navigation";

const HEADER = 72; // fixed nav height plus a little air

function scrollToHash(hash: string, smooth: boolean) {
  const el = hash.length > 1 ? document.getElementById(decodeURIComponent(hash.slice(1))) : null;
  if (!el) return false;
  const top = el.getBoundingClientRect().top + window.scrollY - HEADER;
  window.scrollTo({ top, behavior: smooth ? "smooth" : "auto" });
  return true;
}

/**
 * Makes every link land where it says, site-wide:
 *  - a link to the page you're on scrolls back to the top (otherwise it looks dead),
 *  - a link to a section (/#features) on the page you're on scrolls there,
 *  - arriving on a page with #section scrolls to it once the page has laid out
 *    (Next.js tries before animations and images settle, and lands short).
 */
export function LinkFixes() {
  const path = usePathname();

  useEffect(() => {
    const onClick = (e: MouseEvent) => {
      if (e.defaultPrevented || e.button !== 0 || e.metaKey || e.ctrlKey || e.shiftKey || e.altKey) return;
      const a = (e.target as Element | null)?.closest?.("a[href]") as HTMLAnchorElement | null;
      if (!a || a.target === "_blank" || a.hasAttribute("download")) return;
      const url = new URL(a.href, location.href);
      if (url.origin !== location.origin || url.pathname !== location.pathname || url.search !== location.search) return;

      e.preventDefault();
      if (url.hash) {
        history.replaceState(history.state, "", url.hash);
        scrollToHash(url.hash, true);
      } else {
        history.replaceState(history.state, "", url.pathname + url.search);
        window.scrollTo({ top: 0, behavior: "smooth" });
      }
    };
    document.addEventListener("click", onClick, true);
    return () => document.removeEventListener("click", onClick, true);
  }, []);

  useEffect(() => {
    if (!location.hash) return;
    // Twice: once when painted, once after the entrance animations have moved things.
    const t1 = requestAnimationFrame(() => scrollToHash(location.hash, false));
    const t2 = setTimeout(() => scrollToHash(location.hash, false), 450);
    return () => { cancelAnimationFrame(t1); clearTimeout(t2); };
  }, [path]);

  return null;
}
