/**
 * Where to go after signing in: only a page on this same site. The address is resolved the way
 * the browser would resolve it, so tricks like "/\evil.example" or "//evil.example" (which
 * browsers treat as another site) are caught by comparing the origin, not the first characters.
 */
export function safeNext(next: string | null | undefined, origin: string, fallback = "/account"): string {
  if (!next) return fallback;
  try {
    const url = new URL(next, origin);
    if (url.origin !== new URL(origin).origin) return fallback;
    return url.pathname + url.search + url.hash;
  } catch {
    return fallback;
  }
}
