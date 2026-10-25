"use client";

import { useEffect, useRef } from "react";

/**
 * The hero background: a few thousand points of light drifting on a slow flow field,
 * which every few seconds gather into the four-leaf Ruxip mark and scatter again.
 * The pointer pushes them aside. Plain canvas 2D — no WebGL, so it runs everywhere —
 * and it stops drawing when it's off screen, the tab is hidden, or motion is reduced.
 */
export function PetalField({ className = "" }: { className?: string }) {
  const ref = useRef<HTMLCanvasElement>(null);

  useEffect(() => {
    const canvas = ref.current;
    if (!canvas) return;
    const ctx = canvas.getContext("2d", { alpha: true });
    if (!ctx) return;

    const reduce = window.matchMedia("(prefers-reduced-motion: reduce)").matches;
    const dpr = Math.min(window.devicePixelRatio || 1, 2);
    let w = 0, h = 0, raf = 0, visible = true, t = 0;
    const mouse = { x: -9999, y: -9999 };

    type P = { x: number; y: number; vx: number; vy: number; tx: number; ty: number; s: number; a: number; c: number };
    let ps: P[] = [];

    const leaf = new Path2D("M32 32 C29 20 35 9 50 7 C53 20 46 30 32 32 Z");

    // Points inside the logo, sampled from an offscreen drawing of it.
    function logoPoints(count: number, cx: number, cy: number, size: number) {
      const n = 160;
      const off = document.createElement("canvas");
      off.width = off.height = n;
      const o = off.getContext("2d")!;
      o.scale(n / 64, n / 64);
      for (const r of [0, 90, 180, 270]) {
        o.save(); o.translate(32, 32); o.rotate((r * Math.PI) / 180); o.translate(-32, -32); o.fill(leaf); o.restore();
      }
      const data = o.getImageData(0, 0, n, n).data;
      const inside: [number, number][] = [];
      for (let y = 0; y < n; y += 1) for (let x = 0; x < n; x += 1) if (data[(y * n + x) * 4 + 3] > 128) inside.push([x, y]);
      const pts: [number, number][] = [];
      for (let i = 0; i < count; i++) {
        const [x, y] = inside[(Math.random() * inside.length) | 0];
        pts.push([cx + ((x + Math.random()) / n - 0.5) * size, cy + ((y + Math.random()) / n - 0.5) * size]);
      }
      return pts;
    }

    function resize() {
      const r = canvas!.getBoundingClientRect();
      w = r.width; h = r.height;
      canvas!.width = Math.round(w * dpr); canvas!.height = Math.round(h * dpr);
      ctx!.setTransform(dpr, 0, 0, dpr, 0, 0);
      const count = Math.round(Math.min(2800, Math.max(900, (w * h) / 420)));
      // The mark gathers behind the headline, centred.
      const size = Math.min(h * 0.46, w * 0.7, 520);
      const targets = logoPoints(count, w * 0.5, Math.min(h * 0.3, 330), size);
      ps = targets.map(([tx, ty]) => ({
        x: Math.random() * w, y: Math.random() * h, vx: 0, vy: 0, tx, ty,
        s: Math.random() * 1.1 + 0.4, a: Math.random() * 0.6 + 0.25, c: Math.random(),
      }));
      if (reduce) drawStill();
    }

    function color(c: number, a: number) {
      // From mint (#b9ffe0) to leaf green (#2cc995).
      const r = Math.round(185 - c * 141), g = Math.round(255 - c * 54), b = Math.round(224 - c * 75);
      return `rgba(${r},${g},${b},${a})`;
    }

    function drawStill() {
      ctx!.clearRect(0, 0, w, h);
      for (const p of ps) { ctx!.fillStyle = color(p.c, p.a * 0.8); ctx!.fillRect(p.tx, p.ty, p.s, p.s); }
    }

    // Cycle: drift 6 s, gather 4.5 s, hold, then scatter.
    const CYCLE = 12;
    function frame() {
      raf = requestAnimationFrame(frame);
      if (!visible) return;
      t += 1 / 60;
      const phase = t % CYCLE;
      const gather = phase > 5.5 && phase < 10.5;
      const pull = gather ? Math.min(1, (phase - 5.5) / 1.4) : 0;

      ctx!.globalCompositeOperation = "destination-out";
      ctx!.fillStyle = "rgba(0,0,0,0.22)";
      ctx!.fillRect(0, 0, w, h);
      ctx!.globalCompositeOperation = "lighter";

      const f = 0.0026, tt = t * 0.18;
      for (const p of ps) {
        // Flow field: a cheap, smooth swirl that slowly changes over time.
        const ang = Math.sin(p.x * f + tt) * 1.6 + Math.cos(p.y * f * 1.3 - tt * 0.8) * 1.6 + Math.sin((p.x + p.y) * f * 0.5 + tt * 0.5);
        p.vx += Math.cos(ang) * 0.06 * (1 - pull);
        p.vy += Math.sin(ang) * 0.06 * (1 - pull);

        if (pull > 0) {
          p.vx += (p.tx - p.x) * 0.012 * pull;
          p.vy += (p.ty - p.y) * 0.012 * pull;
        }

        const dx = p.x - mouse.x, dy = p.y - mouse.y, d2 = dx * dx + dy * dy;
        if (d2 < 140 * 140) {
          const k = (1 - Math.sqrt(d2) / 140) * 1.2;
          p.vx += (dx / (Math.sqrt(d2) + 0.01)) * k;
          p.vy += (dy / (Math.sqrt(d2) + 0.01)) * k;
        }

        p.vx *= gather ? 0.86 : 0.94;
        p.vy *= gather ? 0.86 : 0.94;
        p.x += p.vx; p.y += p.vy;

        if (!gather) {
          if (p.x < -10) p.x = w + 10; else if (p.x > w + 10) p.x = -10;
          if (p.y < -10) p.y = h + 10; else if (p.y > h + 10) p.y = -10;
        }

        const speed = Math.min(1, Math.hypot(p.vx, p.vy) / 3);
        ctx!.fillStyle = color(p.c, p.a * (0.55 + speed * 0.45));
        ctx!.fillRect(p.x, p.y, p.s, p.s);
      }
    }

    const onMove = (e: PointerEvent) => {
      const r = canvas.getBoundingClientRect();
      mouse.x = e.clientX - r.left; mouse.y = e.clientY - r.top;
    };
    const onLeave = () => { mouse.x = mouse.y = -9999; };
    const io = new IntersectionObserver(([e]) => { visible = e.isIntersecting && !document.hidden; }, { threshold: 0 });
    const onVis = () => { visible = !document.hidden; };

    resize();
    const ro = new ResizeObserver(resize);
    ro.observe(canvas);
    io.observe(canvas);
    document.addEventListener("visibilitychange", onVis);
    window.addEventListener("pointermove", onMove, { passive: true });
    window.addEventListener("pointerleave", onLeave);
    if (!reduce) raf = requestAnimationFrame(frame);

    return () => {
      cancelAnimationFrame(raf);
      ro.disconnect(); io.disconnect();
      document.removeEventListener("visibilitychange", onVis);
      window.removeEventListener("pointermove", onMove);
      window.removeEventListener("pointerleave", onLeave);
    };
  }, []);

  return <canvas ref={ref} className={className} aria-hidden />;
}
