import { describe, expect, it } from "vitest";
import { safeNext } from "@/lib/safe-next";

const site = "https://ruxip.app";

describe("safeNext", () => {
  it("keeps pages on this site", () => {
    expect(safeNext("/pricing", site)).toBe("/pricing");
    expect(safeNext("/account?upgrade=yearly#pay", site)).toBe("/account?upgrade=yearly#pay");
  });

  it("refuses other sites, however they are written", () => {
    for (const bad of ["//evil.example", "/\\evil.example", "https://evil.example/x", "\\\\evil.example", "javascript:alert(1)"])
      expect(safeNext(bad, site)).toBe("/account");
  });

  it("falls back when there is nothing", () => {
    expect(safeNext(null, site)).toBe("/account");
    expect(safeNext("", site)).toBe("/account");
  });
});
