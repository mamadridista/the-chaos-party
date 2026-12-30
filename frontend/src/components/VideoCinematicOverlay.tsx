import { useEffect, useRef, useState } from "react";
import { CartoonAvatar } from "./CartoonAvatars";
import { type CinematicSoundKind, soundEngine } from "./GameSoundEngine";

export type CinematicType = CinematicSoundKind;

export interface CinematicRequest {
    id: number;
    type: CinematicType;
    title: string;
    subtitle?: string;
    featuredPlayerId?: string;
    featuredCharacterId?: string;
}

interface VideoMeta {
    src: string;
    durationMs: number;
    themeClass: string;
    sparkColor: string;
}

const VIDEO_META: Record<CinematicType, VideoMeta> = {
    "match-start": {
        src: "/assets/videos/match-start.webm",
        durationMs: 3200,
        themeClass: "",
        sparkColor: "#facc15",
    },
    "spy-intro": {
        src: "/assets/videos/spy-intro.webm",
        durationMs: 3200,
        themeClass: "theme-cyan",
        sparkColor: "#38bdf8",
    },
    "fake-it-intro": {
        src: "/assets/videos/fake-it-intro.webm",
        durationMs: 3200,
        themeClass: "theme-magenta",
        sparkColor: "#f472b6",
    },
    "who-would-intro": {
        src: "/assets/videos/who-would-intro.webm",
        durationMs: 3200,
        themeClass: "",
        sparkColor: "#fde047",
    },
    betrayal: {
        src: "/assets/videos/betrayal-cinematic.webm",
        durationMs: 2800,
        themeClass: "theme-crimson",
        sparkColor: "#ef4444",
    },
    victory: {
        src: "/assets/videos/victory-celebration.webm",
        durationMs: 4200,
        themeClass: "",
        sparkColor: "#facc15",
    },
};

function prefersReducedMotion(): boolean {
    if (typeof window === "undefined" || typeof window.matchMedia !== "function") return false;
    return window.matchMedia("(prefers-reduced-motion: reduce)").matches;
}

function prefersSaveData(): boolean {
    if (typeof navigator === "undefined") return false;
    const conn = (navigator as unknown as { connection?: { saveData?: boolean } }).connection;
    return Boolean(conn?.saveData);
}

interface OverlayProps {
    cinematic: CinematicRequest | null;
    onFinish: () => void;
}

export function VideoCinematicOverlay({ cinematic, onFinish }: OverlayProps) {
    const videoRef = useRef<HTMLVideoElement | null>(null);
    const canvasRef = useRef<HTMLCanvasElement | null>(null);
    const [progress, setProgress] = useState(0);
    const reducedMotion = prefersReducedMotion();

    useEffect(() => {
        if (!cinematic) return;
        const meta = VIDEO_META[cinematic.type];
        const effectiveDuration = reducedMotion ? Math.min(2000, meta.durationMs) : meta.durationMs;
        soundEngine.playCinematic(cinematic.type);
        setProgress(0);

        const handleKeyDown = (e: KeyboardEvent) => {
            if (e.key === "Escape") onFinish();
        };
        window.addEventListener("keydown", handleKeyDown);

        const startTime = performance.now();
        const progInterval = window.setInterval(() => {
            const elapsed = performance.now() - startTime;
            setProgress(Math.min(100, (elapsed / effectiveDuration) * 100));
        }, 60);

        const fallbackTimer = window.setTimeout(() => {
            onFinish();
        }, effectiveDuration + 350);

        if (!reducedMotion && videoRef.current) {
            videoRef.current.currentTime = 0;
            videoRef.current.play().catch(() => { });
        }

        const canvas = canvasRef.current;
        let rafId = 0;
        if (!reducedMotion && canvas) {
            canvas.width = 640;
            canvas.height = 400;
            const ctx = canvas.getContext("2d");
            if (ctx) {
                const sparks = Array.from({ length: 42 }, () => {
                    const ang = Math.random() * Math.PI * 2;
                    const spd = 2.5 + Math.random() * 8.5;
                    return {
                        x: 320,
                        y: 200,
                        vx: Math.cos(ang) * spd,
                        vy: Math.sin(ang) * spd,
                        r: 2 + Math.random() * 4.5,
                        life: 1.0,
                    };
                });
                const step = () => {
                    ctx.clearRect(0, 0, 640, 400);
                    for (const s of sparks) {
                        s.x += s.vx;
                        s.y += s.vy;
                        s.vx *= 0.96;
                        s.vy *= 0.96;
                        s.life -= 0.022;
                        if (s.life > 0) {
                            ctx.globalAlpha = s.life;
                            ctx.fillStyle = meta.sparkColor;
                            ctx.beginPath();
                            ctx.arc(s.x, s.y, s.r, 0, Math.PI * 2);
                            ctx.fill();
                        }
                    }
                    ctx.globalAlpha = 1;
                    rafId = window.requestAnimationFrame(step);
                };
                rafId = window.requestAnimationFrame(step);
            }
        }

        return () => {
            window.removeEventListener("keydown", handleKeyDown);
            window.clearInterval(progInterval);
            window.clearTimeout(fallbackTimer);
            window.cancelAnimationFrame(rafId);
        };
    }, [cinematic, onFinish, reducedMotion]);

    if (!cinematic) return null;

    const meta = VIDEO_META[cinematic.type];

    return (
        <div
      className= "cinematic-backdrop"
    onClick = { onFinish }
    role = "dialog"
    aria-modal="true"
    aria-label={ cinematic.title }
    >
        <div
        className={ `cinematic-stage ${meta.themeClass}` }
    onClick = {(e) => e.stopPropagation()
}
      >
    <button
          type="button"
className = "cinematic-skip-btn"
onClick = { onFinish }
aria-label="رد کردن انیمیشن"
    >
    رد کردن ⏭
</button>

    < div className = "cinematic-video-box" >
        {!reducedMotion && (
            <>
            <video
                ref={ videoRef }
src = { meta.src }
autoPlay
muted
playsInline
preload = "none"
onEnded = { onFinish }
    />
    <canvas ref={ canvasRef } className = "cinematic-canvas" />
        </>
          )}

<div className="cinematic-caption" >
    {(cinematic.featuredPlayerId || cinematic.featuredCharacterId) && (
        <div style={ { marginBottom: 6 } }>
            <CartoonAvatar
                  playerId={ cinematic.featuredPlayerId }
characterId = { cinematic.featuredCharacterId }
size = { 66}
mood = { cinematic.type === "betrayal" ? "panic" : "happy" }
animated = {!reducedMotion}
                />
    </div>
            )}
<h2 className="cinematic-title-slam" > { cinematic.title } </h2>
{
    cinematic.subtitle && (
        <p className="cinematic-subtitle" > { cinematic.subtitle } </p>
            )
}
</div>
    </div>

    < div className = "cinematic-progress" >
        <div
            className="cinematic-progress-fill"
style = {{ width: `${progress}%` }}
          />
    </div>
    </div>
    </div>
  );
}

interface HeroVideoBannerProps {
    src: string;
    badgeText: string;
    title: string;
    subtitle: string;
}

export function HeroVideoBanner({
    src,
    badgeText,
    title,
    subtitle,
}: HeroVideoBannerProps) {
    const videoRef = useRef<HTMLVideoElement | null>(null);
    const disableVideo = prefersReducedMotion() || prefersSaveData();

    useEffect(() => {
        if (disableVideo) return;
        const handleVisibility = () => {
            const el = videoRef.current;
            if (!el) return;
            if (document.visibilityState === "hidden") {
                el.pause();
            } else {
                el.play().catch(() => { });
            }
        };
        document.addEventListener("visibilitychange", handleVisibility);
        return () => document.removeEventListener("visibilitychange", handleVisibility);
    }, [disableVideo]);

    return (
        <div className= "hero-video-wrap" >
        {!disableVideo && (
            <video
          ref={ videoRef }
    className = "hero-video-el"
    src = { src }
    autoPlay
    loop
    muted
    playsInline
    preload = "metadata"
        />
      )
}
<div className="hero-video-overlay" >
    <div style={ { display: "flex", justifyContent: "space-between" } }>
        <span className="badge badge-wait" > { badgeText } </span>
            < span className = "badge badge-epic" > { disableVideo? "⚡ سبک": "🎬 LIVE" } </span>
                </div>
                < div style = {{ textAlign: "center" }}>
                    <h1 className="hero-title" > { title } </h1>
                        < p
style = {{
    margin: "2px 0 0",
        fontSize: 13,
            fontWeight: 800,
                color: "#f8fafc",
                    textShadow: "0 2px 6px #090518",
            }}
          >
{ subtitle }
    </p>
    </div>
    </div>
    </div>
  );
}