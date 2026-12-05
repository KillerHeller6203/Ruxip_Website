import { describe, expect, it, vi } from "vitest";

vi.mock("next/headers", () => ({ cookies: async () => ({ get: () => undefined }) }));

import { errorText } from "@/lib/api";

describe("errorText", () => {
  it("reads the server's error message", () =>
    expect(errorText({ error: { message: "Sign in again." } })).toBe("Sign in again."));

  it("falls back when there is no message", () => {
    expect(errorText({})).toBe("Something went wrong.");
    expect(errorText(null, "Nope")).toBe("Nope");
    expect(errorText({ error: { message: 42 } })).toBe("Something went wrong.");
  });
});
