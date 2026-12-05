"use client";

import { motion } from "motion/react";
import { useState } from "react";
import { WindowsIcon, Check } from "@/components/icons";

/** The big download button: a short progress sweep so the click feels answered. */
export function DownloadButton({ url }: { url: string }) {
  const [state, setState] = useState<"idle" | "starting" | "started">("idle");
  if (!url) {
    return (
      <span aria-disabled className="btn btn-leaf h-14 min-w-[280px] cursor-not-allowed px-8 text-[16px] opacity-60">
        <WindowsIcon className="size-[18px]" /> Download coming soon
      </span>
    );
  }
  return (
    <a
      href={url}
      download
      onClick={() => { setState("starting"); setTimeout(() => setState("started"), 1200); }}
      className="btn btn-leaf relative h-14 min-w-[280px] overflow-hidden px-8 text-[16px]"
    >
      {state === "starting" && (
        <motion.span className="absolute inset-y-0 left-0 bg-white/30" initial={{ width: 0 }} animate={{ width: "100%" }} transition={{ duration: 1.2, ease: [0.16, 1, 0.3, 1] }} />
      )}
      <span className="relative inline-flex items-center gap-2.5">
        {state === "started" ? <><Check className="size-5" /> Download started</> : <><WindowsIcon className="size-[18px]" /> Download for Windows</>}
      </span>
    </a>
  );
}
