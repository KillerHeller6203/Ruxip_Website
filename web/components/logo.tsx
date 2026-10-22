// The four-leaf Ruxip mark, drawn inline so it stays crisp at any size.
export function LogoMark({ size = 24, className = "" }: { size?: number; className?: string }) {
  const leaf = "M32 32 C29 20 35 9 50 7 C53 20 46 30 32 32 Z";
  return (
    <svg width={size} height={size} viewBox="0 0 64 64" className={className} aria-hidden>
      <defs>
        <linearGradient id="rx-leaf" gradientUnits="userSpaceOnUse" x1="8" y1="6" x2="56" y2="58">
          <stop offset="0" stopColor="#6BF0B4" />
          <stop offset="1" stopColor="#0E9A74" />
        </linearGradient>
      </defs>
      <g fill="url(#rx-leaf)">
        {[0, 90, 180, 270].map((r, i) => (
          <path key={r} d={leaf} transform={`rotate(${r} 32 32)`} opacity={i % 2 ? 0.8 : 1} />
        ))}
      </g>
    </svg>
  );
}

export function Wordmark({ className = "" }: { className?: string }) {
  return (
    <span className={`inline-flex items-center gap-2.5 ${className}`}>
      <LogoMark size={26} />
      <span className="text-[17px] font-semibold tracking-[-0.03em]">Ruxip</span>
    </span>
  );
}
