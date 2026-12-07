import { ImageResponse } from "next/og";
import { site } from "@/lib/site";

// The card shown when a Ruxip link is shared (WhatsApp, LinkedIn, X, Slack, iMessage).
export const alt = `${site.name}: ${site.tagline}`;
export const size = { width: 1200, height: 630 };
export const contentType = "image/png";

const petal = "M32 32 C29 20 35 9 50 7 C53 20 46 30 32 32 Z";
const logo = `data:image/svg+xml;utf8,${encodeURIComponent(
  `<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 64 64"><defs><linearGradient id="g" gradientUnits="userSpaceOnUse" x1="8" y1="6" x2="56" y2="58"><stop offset="0" stop-color="#6BF0B4"/><stop offset="1" stop-color="#0E9A74"/></linearGradient></defs><g fill="url(#g)"><path d="${petal}"/><path opacity="0.8" transform="rotate(90 32 32)" d="${petal}"/><path transform="rotate(180 32 32)" d="${petal}"/><path opacity="0.8" transform="rotate(270 32 32)" d="${petal}"/></g></svg>`,
)}`;

export default function OpenGraphImage() {
  return new ImageResponse(
    (
      <div
        style={{
          width: "100%", height: "100%", display: "flex", flexDirection: "column", justifyContent: "space-between",
          padding: "72px 80px", background: "#09090b", color: "#ededef",
          backgroundImage: "radial-gradient(circle at 78% 30%, rgba(44,201,149,0.28), transparent 55%)",
        }}
      >
        <div style={{ display: "flex", alignItems: "center", gap: 18 }}>
          {/* eslint-disable-next-line @next/next/no-img-element */}
          <img src={logo} width={56} height={56} alt="" />
          <div style={{ fontSize: 40, fontWeight: 600, letterSpacing: -1 }}>{site.name}</div>
        </div>

        <div style={{ display: "flex", flexDirection: "column", gap: 24 }}>
          <div style={{ display: "flex", fontSize: 88, fontWeight: 600, letterSpacing: -3, lineHeight: 1.02 }}>
            Your Windows,&nbsp;<span style={{ color: "#6bf0b4" }}>handled.</span>
          </div>
          <div style={{ fontSize: 30, color: "#a1a1aa", lineHeight: 1.4, maxWidth: 900 }}>
            An AI helper on your PC. Ask in plain words, see every step first, undo after.
          </div>
        </div>

        <div style={{ display: "flex", gap: 14, fontSize: 22, color: "#71717a" }}>
          <span>Free</span><span>·</span><span>Windows 10 and 11</span><span>·</span><span>No admin needed to install</span>
        </div>
      </div>
    ),
    size,
  );
}
