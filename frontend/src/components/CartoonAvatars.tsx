import { useEffect, useRef } from "react";
import {
  type AvatarMood,
  CARTOON_CHARACTERS,
  getCharacterById,
  getPlayerCharacterId,
} from "./characterCatalog";
import { soundEngine } from "./GameSoundEngine";

interface CartoonAvatarProps {
  playerId?: string;
  characterId?: string;
  size?: number;
  mood?: AvatarMood;
  animated?: boolean;
}

export function CartoonAvatar({
  playerId,
  characterId,
  size = 58,
  mood = "idle",
  animated = true,
}: CartoonAvatarProps) {
  const resolvedId =
    characterId ??
    (playerId ? getPlayerCharacterId(playerId) : CARTOON_CHARACTERS[0].id);
  const c = getCharacterById(resolvedId);
  const animClass = animated ? `anim-${mood}` : "";

  const moodIcon =
    mood === "panic"
      ? "💦"
      : mood === "sleep"
      ? "💤"
      : mood === "angry"
      ? "💢"
      : mood === "victory"
      ? "👑"
      : mood === "happy"
      ? "✨"
      : null;

  const showSparkles = animated && (mood === "happy" || mood === "victory");

  return (
    <span
      className={`avatar-card-wrap ${animClass}`}
      style={{ width: size, height: size }}
      title={`${c.nameFa} — ${c.trait}`}
    >
      <span className="avatar-halo" style={{ background: c.glowColor }} />
      <span className="avatar-ground-shadow" />
      <span className="avatar-img-layer">
        <img
          src={c.imageUrl}
          alt={c.nameFa}
          className="avatar-img"
          loading="lazy"
          decoding="async"
          draggable={false}
        />
        {animated && <span className="avatar-shine-sweep" />}
      </span>
      {showSparkles && (
        <>
          <span className="avatar-orbit-star s1">✦</span>
          <span className="avatar-orbit-star s2">★</span>
        </>
      )}
      {moodIcon && <span className={`avatar-mood-badge mood-${mood}`}>{moodIcon}</span>}
    </span>
  );
}

interface CharacterPickerProps {
  selectedId: string;
  onSelect: (characterId: string) => void;
}

export function CharacterPicker({ selectedId, onSelect }: CharacterPickerProps) {
  const activeChar = getCharacterById(selectedId);

  return (
    <div style={{ marginBottom: 14 }}>
      <div style={{ display: "flex", justifyContent: "space-between", alignItems: "center", marginBottom: 8 }}>
        <strong style={{ fontSize: 14 }}>🎭 انتخاب قهرمان کارتونی</strong>
        <span
          className={`badge ${
            activeChar.rarity === "افسانه‌ای"
              ? "badge-wait"
              : activeChar.rarity === "حماسی"
              ? "badge-epic"
              : "badge-cyan"
          }`}
        >
          {activeChar.rarity}
        </span>
      </div>

      <div className="char-showcase">
        <CartoonAvatar characterId={activeChar.id} size={92} mood="happy" animated />
        <div style={{ flex: 1, minWidth: 0 }}>
          <div style={{ display: "flex", alignItems: "center", gap: 6, flexWrap: "wrap" }}>
            <strong style={{ fontSize: 16, color: "#fef08a" }}>{activeChar.nameFa}</strong>
            <span style={{ fontSize: 11, color: "var(--muted)" }}>{activeChar.trait}</span>
          </div>
          <p style={{ margin: "4px 0 8px", fontSize: 12, color: "#e2e8f0", lineHeight: 1.5 }}>
            {activeChar.description}
          </p>
        </div>
      </div>

      <div className="char-picker-grid">
        {CARTOON_CHARACTERS.map((char) => {
          const isSelected = char.id === selectedId;
          return (
            <button
              key={char.id}
              type="button"
              className={`char-choice-btn ${isSelected ? "selected" : ""}`}
              onClick={() => {
                soundEngine.playClick();
                onSelect(char.id);
              }}
            >
              <CartoonAvatar
                characterId={char.id}
                size={54}
                mood={isSelected ? "happy" : "idle"}
                animated={isSelected}
              />
              <span style={{ fontSize: 10, fontWeight: 800 }}>{char.nameFa}</span>
            </button>
          );
        })}
      </div>
    </div>
  );
}

interface ConfettiPiece {
  x: number;
  y: number;
  vx: number;
  vy: number;
  wobble: number;
  wobbleSpeed: number;
  size: number;
  color: string;
  rot: number;
  vrot: number;
  isStar: boolean;
}

const CONFETTI_COLORS = [
  "#facc15",
  "#fb923c",
  "#f472b6",
  "#38bdf8",
  "#4ade80",
  "#c084fc",
  "#ffffff",
];

export function ConfettiBurst({ active }: { active: boolean }) {
  const canvasRef = useRef<HTMLCanvasElement | null>(null);

  useEffect(() => {
    if (!active) return;
    if (window.matchMedia?.("(prefers-reduced-motion: reduce)").matches) return;

    const canvas = canvasRef.current;
    if (!canvas) return;
    const ctx = canvas.getContext("2d");
    if (!ctx) return;

    const resize = () => {
      canvas.width = window.innerWidth;
      canvas.height = window.innerHeight;
    };
    resize();
    window.addEventListener("resize", resize);

    const pieces: ConfettiPiece[] = Array.from({ length: 95 }, (_, idx) => ({
      x: Math.random() * canvas.width,
      y: -25 - Math.random() * canvas.height * 0.75,
      vx: (Math.random() - 0.5) * 3.8,
      vy: 2.0 + Math.random() * 4.0,
      wobble: Math.random() * Math.PI * 2,
      wobbleSpeed: 0.06 + Math.random() * 0.08,
      size: 6 + Math.random() * 7,
      color: CONFETTI_COLORS[idx % CONFETTI_COLORS.length],
      rot: Math.random() * Math.PI * 2,
      vrot: (Math.random() - 0.5) * 0.2,
      isStar: idx % 4 === 0,
    }));

    let rafId = 0;
    const render = () => {
      ctx.clearRect(0, 0, canvas.width, canvas.height);
      for (const p of pieces) {
        p.wobble += p.wobbleSpeed;
        p.x += p.vx + Math.sin(p.wobble) * 1.1;
        p.y += p.vy;
        p.rot += p.vrot;
        if (p.y > canvas.height + 24) {
          p.y = -18;
          p.x = Math.random() * canvas.width;
        }
        ctx.save();
        ctx.translate(p.x, p.y);
        ctx.rotate(p.rot);
        ctx.fillStyle = p.color;
        if (p.isStar) {
          ctx.beginPath();
          for (let i = 0; i < 8; i++) {
            const a = (i * Math.PI) / 4;
            const r = i % 2 === 0 ? p.size * 0.72 : p.size * 0.28;
            const px = Math.cos(a) * r;
            const py = Math.sin(a) * r;
            if (i === 0) ctx.moveTo(px, py);
            else ctx.lineTo(px, py);
          }
          ctx.closePath();
          ctx.fill();
        } else {
          const flip = Math.cos(p.wobble * 1.6);
          ctx.scale(1, Math.max(0.22, Math.abs(flip)));
          ctx.fillRect(-p.size / 2, -p.size * 0.38, p.size, p.size * 0.76);
        }
        ctx.restore();
      }
      rafId = window.requestAnimationFrame(render);
    };
    rafId = window.requestAnimationFrame(render);

    return () => {
      window.cancelAnimationFrame(rafId);
      window.removeEventListener("resize", resize);
    };
  }, [active]);

  if (!active) return null;
  return <canvas ref={canvasRef} className="confetti-canvas" />;
}
