// Small line icons, 1.6px stroke, matching the desktop app's icon style.
type P = { className?: string };
const base = { fill: "none", stroke: "currentColor", strokeWidth: 1.6, strokeLinecap: "round" as const, strokeLinejoin: "round" as const };

export const WindowsIcon = ({ className }: P) => (
  <svg viewBox="0 0 16 16" className={className} fill="currentColor" aria-hidden><path d="M0 2.2 6.5 1.3v6.2H0zm7.3-1 8.7-1.2v7.5H7.3zM0 8.4h6.5v6.3L0 13.8zm7.3 0H16V16l-8.7-1.2z" /></svg>
);
export const Arrow = ({ className }: P) => (<svg viewBox="0 0 16 16" className={className} {...base} aria-hidden><path d="M3 8h10M9 4l4 4-4 4" /></svg>);
export const Check = ({ className }: P) => (<svg viewBox="0 0 16 16" className={className} {...base} aria-hidden><path d="m3 8.5 3.2 3L13 4.5" /></svg>);
export const Undo = ({ className }: P) => (<svg viewBox="0 0 16 16" className={className} {...base} aria-hidden><path d="M5 3 2 6l3 3" /><path d="M2 6h7.5a4 4 0 0 1 0 8H7" /></svg>);
export const Shield = ({ className }: P) => (<svg viewBox="0 0 24 24" className={className} {...base} aria-hidden><path d="M12 3 4.5 6v5.5c0 4.6 3.1 8.2 7.5 9.5 4.4-1.3 7.5-4.9 7.5-9.5V6z" /><path d="m8.8 12 2.2 2.2 4.4-4.4" /></svg>);
export const Eye = ({ className }: P) => (<svg viewBox="0 0 24 24" className={className} {...base} aria-hidden><path d="M2.5 12S6 5.5 12 5.5 21.5 12 21.5 12 18 18.5 12 18.5 2.5 12 2.5 12z" /><circle cx="12" cy="12" r="3" /></svg>);
export const Lock = ({ className }: P) => (<svg viewBox="0 0 24 24" className={className} {...base} aria-hidden><rect x="4.5" y="10.5" width="15" height="10" rx="2.5" /><path d="M8 10.5V8a4 4 0 0 1 8 0v2.5" /></svg>);
export const History = ({ className }: P) => (<svg viewBox="0 0 24 24" className={className} {...base} aria-hidden><path d="M3.5 12a8.5 8.5 0 1 0 2.5-6" /><path d="M3.5 4v4h4" /><path d="M12 8v4l3 2" /></svg>);
export const Sliders = ({ className }: P) => (<svg viewBox="0 0 24 24" className={className} {...base} aria-hidden><path d="M4 7h10M18 7h2M4 17h4M12 17h8" /><circle cx="16" cy="7" r="2" /><circle cx="10" cy="17" r="2" /></svg>);
export const Folder = ({ className }: P) => (<svg viewBox="0 0 24 24" className={className} {...base} aria-hidden><path d="M3.5 7.5a2 2 0 0 1 2-2h4l2 2h7a2 2 0 0 1 2 2v8a2 2 0 0 1-2 2h-13a2 2 0 0 1-2-2z" /></svg>);
export const Clock = ({ className }: P) => (<svg viewBox="0 0 24 24" className={className} {...base} aria-hidden><circle cx="12" cy="12" r="8.5" /><path d="M12 7.5V12l3 2" /></svg>);
export const Mic = ({ className }: P) => (<svg viewBox="0 0 24 24" className={className} {...base} aria-hidden><rect x="9" y="3.5" width="6" height="11" rx="3" /><path d="M5.5 11.5a6.5 6.5 0 0 0 13 0M12 18v2.5" /></svg>);
export const Globe = ({ className }: P) => (<svg viewBox="0 0 24 24" className={className} {...base} aria-hidden><circle cx="12" cy="12" r="8.5" /><path d="M3.5 12h17M12 3.5c2.5 2.6 3.5 5.4 3.5 8.5s-1 5.9-3.5 8.5c-2.5-2.6-3.5-5.4-3.5-8.5s1-5.9 3.5-8.5z" /></svg>);
export const Apps = ({ className }: P) => (<svg viewBox="0 0 24 24" className={className} {...base} aria-hidden><rect x="4" y="4" width="7" height="7" rx="2" /><rect x="13" y="4" width="7" height="7" rx="2" /><rect x="4" y="13" width="7" height="7" rx="2" /><rect x="13" y="13" width="7" height="7" rx="2" /></svg>);
export const Brain = ({ className }: P) => (<svg viewBox="0 0 24 24" className={className} {...base} aria-hidden><path d="M7 3.5h10a1 1 0 0 1 1 1v16l-6-4-6 4v-16a1 1 0 0 1 1-1z" /><path d="M9.5 8h5M9.5 11h3.5" /></svg>);
export const Scan = ({ className }: P) => (<svg viewBox="0 0 24 24" className={className} {...base} aria-hidden><path d="M4 8V5.5A1.5 1.5 0 0 1 5.5 4H8M16 4h2.5A1.5 1.5 0 0 1 20 5.5V8M20 16v2.5a1.5 1.5 0 0 1-1.5 1.5H16M8 20H5.5A1.5 1.5 0 0 1 4 18.5V16" /><path d="M8 10h8M8 14h5" /></svg>);
export const Plus = ({ className }: P) => (<svg viewBox="0 0 16 16" className={className} {...base} aria-hidden><path d="M8 3v10M3 8h10" /></svg>);
