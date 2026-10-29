// Two endless rows of real requests, moving in opposite directions.
const rowA = [
  "Turn on dark mode", "Tidy my Downloads", "Why is my PC slow?", "Mute Teams notifications", "Set brightness to 40%",
  "Zip this folder and put it on the Desktop", "Forget the hostel Wi-Fi", "Show file extensions", "What's using my battery?",
  "Snap Chrome to the left", "Bring back the file I deleted",
];
const rowB = [
  "Remind me to stretch every hour", "What does this error say?", "Pause the music", "Delete downloads older than 30 days",
  "Eject my USB", "Switch keyboard to Bengali", "Night mode at 10 pm", "Rename my photos by date", "Ping google",
  "Make screen 2 the main one", "Focus for 25 minutes",
];

function Row({ items, reverse = false, dur }: { items: string[]; reverse?: boolean; dur: number }) {
  const all = [...items, ...items];
  return (
    <div className="marquee-mask overflow-hidden">
      <div className="marquee py-1.5" data-reverse={reverse ? "" : undefined} style={{ ["--dur" as string]: `${dur}s` }}>
        {all.map((t, i) => (
          <span key={i} className="chip h-10 shrink-0 px-4 text-[14px] text-fg-2" aria-hidden={i >= items.length}>
            <span className="text-leaf/70">›</span> {t}
          </span>
        ))}
      </div>
    </div>
  );
}

export function Commands() {
  return (
    <section aria-label="Things you can ask" className="relative py-10">
      <p className="t-eyebrow mb-6 text-center">Just ask</p>
      <div className="space-y-3">
        <Row items={rowA} dur={56} />
        <Row items={rowB} reverse dur={64} />
      </div>
    </section>
  );
}
