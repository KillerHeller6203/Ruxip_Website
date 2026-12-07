import { describe, expect, it } from "vitest";
import { inr, plans, nav } from "@/lib/site";

describe("inr", () => {
  it("shows zero plainly", () => expect(inr(0)).toBe("₹0"));
  it("uses Indian digit grouping", () => {
    expect(inr(499)).toBe("₹499");
    expect(inr(4990)).toBe("₹4,990");
    expect(inr(125000)).toBe("₹1,25,000");
  });
});

describe("plans", () => {
  const free = plans.find((p) => p.id === "free")!;
  const pro = plans.find((p) => p.id === "pro")!;

  it("has a free and a pro plan", () => {
    expect(free).toBeDefined();
    expect(pro).toBeDefined();
  });

  it("free costs nothing", () => {
    expect(free.monthly).toBe(0);
    expect(free.yearly).toBe(0);
  });

  it("yearly pro is cheaper than twelve months, but not free", () => {
    expect(pro.yearly).toBeGreaterThan(0);
    expect(pro.yearly).toBeLessThan(pro.monthly * 12);
  });

  it("every plan lists features and a button label", () => {
    for (const p of plans) {
      expect(p.features.length).toBeGreaterThan(0);
      expect(p.cta.length).toBeGreaterThan(0);
    }
  });
});

describe("nav", () => {
  it("only links inside the site", () => {
    for (const n of nav) expect(n.href.startsWith("/")).toBe(true);
  });
});

import { credits, packs } from "@/lib/site";

describe("credit packs", () => {
  it("cost something and add credits", () => {
    for (const p of packs) {
      expect(p.price).toBeGreaterThan(0);
      expect(p.credits).toBeGreaterThan(0);
    }
  });

  it("bigger packs never cost more per credit", () => {
    const sorted = [...packs].sort((a, b) => a.credits - b.credits);
    for (let i = 1; i < sorted.length; i++)
      expect(sorted[i].price / sorted[i].credits).toBeLessThanOrEqual(sorted[i - 1].price / sorted[i - 1].credits);
  });

  it("have unique ids the server knows", () => {
    expect(new Set(packs.map((p) => p.id)).size).toBe(packs.length);
    for (const p of packs) expect(["small", "medium", "large"]).toContain(p.id);
  });

  it("Pro gives more daily credits than Free", () => expect(credits.pro).toBeGreaterThan(credits.free));
});
