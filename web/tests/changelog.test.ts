import { describe, expect, it } from "vitest";
import { changelog } from "@/lib/changelog";

describe("changelog", () => {
  it("has entries, each with items to read", () => {
    expect(changelog.length).toBeGreaterThan(0);
    for (const e of changelog) {
      expect(e.title.length).toBeGreaterThan(0);
      expect(e.items.length).toBeGreaterThan(0);
    }
  });

  it("lists each version once, newest first", () => {
    const versions = changelog.map((e) => e.version);
    expect(new Set(versions).size).toBe(versions.length);

    const num = (v: string) => v.split(".").map(Number);
    for (let i = 1; i < versions.length; i++) {
      const [a, b] = [num(versions[i - 1]), num(versions[i])];
      const newer = a[0] > b[0] || (a[0] === b[0] && (a[1] ?? 0) >= (b[1] ?? 0));
      expect(newer).toBe(true);
    }
  });
});
