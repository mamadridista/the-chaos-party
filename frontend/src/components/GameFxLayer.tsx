import { useEffect, useRef, useState } from "react";
import { type FxEvent, type FxPreset, fxListeners } from "./gameFx";

interface FxParticle {
  x: number;
  y: number;
  vx: number;
  vy: number;
  gravity: number;
  size: number;
  rot: number;
  vrot: number;
  life: number;
  decay: number;
  color: string;
  shape: "star" | "circle" | "diamond" | "spark";
}

interface FxRing {
  x: number;
  y: number;
  r: number;
  maxR: number;
  color: string;
  life: number;
}

const PRESET_COLORS: Record<FxPreset, string[]> = {
  star: ["#fde047", "#38bdf8", "#ffffff", "#c084fc"],
  gold: ["#facc15", "#fef08a", "#fb923c", "#ffffff"],
  danger: ["#ef4444", "#fb923c", "#fde047", "#ffffff"],
  success: ["#4ade80", "#22c55e", "#bef264", "#ffffff"],
  epic: ["#c084fc", "#f472b6", "#38bdf8", "#fef08a"],
  victory: ["#facc15", "#f472b6", "#38bdf8", "#4ade80", "#fb923c", "#ffffff"],
};

function drawFourPointStar(ctx: CanvasRenderingContext2D, r: number): void {
  ctx.beginPath();
  for (let i = 0; i < 8; i++) {
    const ang = (i * Math.PI) / 4;
    const rad = i % 2 === 0 ? r : r * 0.36;
    const px = Math.cos(ang) * rad;
    const py = Math.sin(ang) * rad;
    if (i === 0) ctx.moveTo(px, py);
    else ctx.lineTo(px, py);
  }
  ctx.closePath();
  ctx.fill();
}

export default function GameFxLayer() {
  const canvasRef = useRef<HTMLCanvasElement | null>(null);
  const [flashColor, setFlashColor] = useState<string | null>(null);

  useEffect(() => {
    const prefersReduced =
      typeof window !== "undefined" &&
      window.matchMedia?.("(prefers-reduced-motion: reduce)").matches;
    if (prefersReduced) return;

    const canvas = canvasRef.current;
    if (!canvas) return;
    const ctx = canvas.getContext("2d");
    if (!ctx) return;

    const particles: FxParticle[] = [];
    const rings: FxRing[] = [];
    let rafId = 0;
    let running = false;

    const resize = () => {
      const dpr = Math.min(window.devicePixelRatio || 1, 2);
      canvas.width = Math.floor(window.innerWidth * dpr);
      canvas.height = Math.floor(window.innerHeight * dpr);
      ctx.setTransform(dpr, 0, 0, dpr, 0, 0);
    };
    resize();
    window.addEventListener("resize", resize);

    const startLoop = () => {
      if (running) return;
      running = true;
      rafId = window.requestAnimationFrame(tick);
    };

    const spawnBurst = (x: number, y: number, preset: FxPreset, count = 14) => {
      const palette = PRESET_COLORS[preset];
      const maxAllow = Math.min(count, Math.max(0, 120 - particles.length));
      for (let i = 0; i < maxAllow; i++) {
        const ang = (Math.PI * 2 * i) / Math.max(1, maxAllow) + (Math.random() - 0.5) * 0.5;
        const speed = (preset === "victory" ? 4.2 : 2.6) + Math.random() * 5.2;
        const shapes: FxParticle["shape"][] = ["star", "diamond", "circle", "spark"];
        particles.push({
          x,
          y,
          vx: Math.cos(ang) * speed,
          vy: Math.sin(ang) * speed - 1.4,
          gravity: 0.14,
          size: 4.5 + Math.random() * 5.5,
          rot: Math.random() * Math.PI * 2,
          vrot: (Math.random() - 0.5) * 0.25,
          life: 1,
          decay: 0.024 + Math.random() * 0.016,
          color: palette[Math.floor(Math.random() * palette.length)],
          shape: shapes[i % shapes.length],
        });
      }
      rings.push({ x, y, r: 8, maxR: preset === "victory" ? 130 : 54, color: palette[0], life: 0.85 });
      startLoop();
    };

    const tick = () => {
      ctx.clearRect(0, 0, window.innerWidth, window.innerHeight);

      for (let i = rings.length - 1; i >= 0; i--) {
        const rg = rings[i];
        rg.r += (rg.maxR - rg.r) * 0.18;
        rg.life -= 0.055;
        if (rg.life <= 0) {
          rings.splice(i, 1);
          continue;
        }
        ctx.save();
        ctx.globalAlpha = rg.life * 0.7;
        ctx.strokeStyle = rg.color;
        ctx.lineWidth = 3 * rg.life;
        ctx.beginPath();
        ctx.arc(rg.x, rg.y, rg.r, 0, Math.PI * 2);
        ctx.stroke();
        ctx.restore();
      }

      for (let i = particles.length - 1; i >= 0; i--) {
        const p = particles[i];
        p.x += p.vx;
        p.y += p.vy;
        p.vy += p.gravity;
        p.vx *= 0.96;
        p.rot += p.vrot;
        p.life -= p.decay;
        if (p.life <= 0) {
          particles.splice(i, 1);
          continue;
        }
        ctx.save();
        ctx.globalAlpha = Math.max(0, p.life);
        ctx.translate(p.x, p.y);
        ctx.rotate(p.rot);
        ctx.fillStyle = p.color;
        const s = p.size * (0.5 + p.life * 0.65);
        if (p.shape === "star") drawFourPointStar(ctx, s);
        else if (p.shape === "diamond") {
          ctx.beginPath();
          ctx.moveTo(0, -s);
          ctx.lineTo(s * 0.65, 0);
          ctx.lineTo(0, s);
          ctx.lineTo(-s * 0.65, 0);
          ctx.closePath();
          ctx.fill();
        } else if (p.shape === "spark") {
          ctx.fillRect(-s * 0.8, -s * 0.22, s * 1.6, s * 0.44);
        } else {
          ctx.beginPath();
          ctx.arc(0, 0, s * 0.48, 0, Math.PI * 2);
          ctx.fill();
        }
        ctx.restore();
      }

      if (particles.length > 0 || rings.length > 0) rafId = window.requestAnimationFrame(tick);
      else running = false;
    };

    let flashTimeout = 0;
    let shakeTimeout = 0;
    const handleEvent = (ev: FxEvent) => {
      if (ev.kind === "burst") spawnBurst(ev.x, ev.y, ev.preset, ev.count ?? 14);
      else if (ev.kind === "flash") {
        setFlashColor(ev.color);
        window.clearTimeout(flashTimeout);
        flashTimeout = window.setTimeout(() => setFlashColor(null), 220);
      } else if (ev.kind === "shake") {
        const cls = ev.level === "hard" ? "screen-shake-hard" : "screen-shake-soft";
        document.body.classList.remove("screen-shake-soft", "screen-shake-hard");
        void document.body.offsetWidth;
        document.body.classList.add(cls);
        window.clearTimeout(shakeTimeout);
        shakeTimeout = window.setTimeout(() => {
          document.body.classList.remove("screen-shake-soft", "screen-shake-hard");
        }, 420);
      }
    };
    fxListeners.add(handleEvent);

    const handlePointerDown = (e: PointerEvent) => {
      const target = e.target as HTMLElement | null;
      if (!target) return;
      const btn = target.closest(
        ".btn:not(:disabled), .vs-card:not(:disabled), .ring-node.is-clickable, .suitcase-card.inspectable, .round-pill:not(:disabled), .char-choice-btn"
      ) as HTMLElement | null;
      if (!btn) return;
      let preset: FxPreset = "star";
      if (btn.classList.contains("btn-danger") || btn.classList.contains("red")) preset = "danger";
      else if (btn.classList.contains("btn-success")) preset = "success";
      else if (btn.classList.contains("btn-secondary") || btn.classList.contains("round-pill")) preset = "gold";
      else if (btn.classList.contains("btn-primary")) preset = "epic";
      spawnBurst(e.clientX, e.clientY, preset, 11);
    };
    window.addEventListener("pointerdown", handlePointerDown, { passive: true });

    return () => {
      fxListeners.delete(handleEvent);
      window.removeEventListener("resize", resize);
      window.removeEventListener("pointerdown", handlePointerDown);
      window.cancelAnimationFrame(rafId);
      window.clearTimeout(flashTimeout);
      window.clearTimeout(shakeTimeout);
      document.body.classList.remove("screen-shake-soft", "screen-shake-hard");
    };
  }, []);

  return (
    <>
      <canvas ref={canvasRef} className="fx-canvas-layer" />
      {flashColor && <div className="fx-impact-flash" style={{ background: flashColor }} />}
    </>
  );
}
