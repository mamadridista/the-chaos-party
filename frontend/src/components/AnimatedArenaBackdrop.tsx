import { memo } from "react";

export type ArenaTheme =
  | "party"
  | "spy"
  | "fakeit"
  | "whowould"
  | "duel"
  | "bomb"
  | "auction"
  | "sheriff"
  | "minority"
  | "court"
  | "heist"
  | "standoff"
  | "pirate"
  | "swap"
  | "chalice"
  | "elevator"
  | "victory";

const FLOATING_SHAPES = [
  { sym: "✦", left: "8%", top: "14%", dur: "14s", delay: "0s", size: 18 },
  { sym: "●", left: "86%", top: "18%", dur: "18s", delay: "-4s", size: 14 },
  { sym: "◆", left: "16%", top: "68%", dur: "16s", delay: "-7s", size: 16 },
  { sym: "✦", left: "78%", top: "74%", dur: "15s", delay: "-2s", size: 22 },
  { sym: "▲", left: "50%", top: "86%", dur: "20s", delay: "-9s", size: 14 },
  { sym: "★", left: "90%", top: "46%", dur: "17s", delay: "-5s", size: 16 },
  { sym: "✦", left: "6%", top: "44%", dur: "19s", delay: "-11s", size: 15 },
];

const AnimatedArenaBackdrop = memo(function AnimatedArenaBackdrop({
  theme = "party",
}: {
  theme?: ArenaTheme;
}) {
  return (
    <div className={`arena-backdrop theme-${theme}`} aria-hidden="true">
      <div className="arena-sunburst" />
      <div className="arena-halftone" />
      <div className="arena-floaters">
        {FLOATING_SHAPES.map((s, idx) => (
          <span
            key={idx}
            className="arena-floater"
            style={{
              left: s.left,
              top: s.top,
              fontSize: s.size,
              animationDuration: s.dur,
              animationDelay: s.delay,
            }}
          >
            {s.sym}
          </span>
        ))}
      </div>
      <div className="arena-vignette" />
    </div>
  );
});

export default AnimatedArenaBackdrop;
