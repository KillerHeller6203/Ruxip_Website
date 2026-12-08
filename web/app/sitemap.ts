import type { MetadataRoute } from "next";
import { site } from "@/lib/site";

// The public pages search engines should list. Signed-in pages (account, sign-in) are left out.
const pages = ["", "/pricing", "/download", "/help", "/safety", "/changelog", "/privacy", "/terms"];

export default function sitemap(): MetadataRoute.Sitemap {
  const base = site.url.replace(/\/$/, "");
  return pages.map((path) => ({
    url: `${base}${path}`,
    lastModified: new Date(),
    changeFrequency: path === "" ? "weekly" : "monthly",
    priority: path === "" ? 1 : 0.7,
  }));
}
