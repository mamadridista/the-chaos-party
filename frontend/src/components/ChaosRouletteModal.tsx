import { useEffect, useState } from "react";
import { gameFx } from "./gameFx";
import { soundEngine } from "./GameSoundEngine";
import { ALL_MINI_GAMES, getMiniGameMeta } from "./MiniGameCatalog";
import type { ShowTwistType } from "../types/arcade";
import type { ActiveMiniGameType } from "../types/room";

interface Props {
  roundNumber: number;
  totalRounds: number;
  targetMiniGame: ActiveMiniGameType | null;
  twist: ShowTwistType;
  twistLabel: string;
  onComplete: () => void;
}

export default function ChaosRouletteModal({
  roundNumber,
  totalRounds,
  targetMiniGame,
  twist,
  twistLabel,
  onComplete,
}: Props) {
  const [cursorIdx, setCursorIdx] = useState(0);
  const [landed, setLanded] = useState(false);

  useEffect(() => {
    if (!targetMiniGame) return;
    setLanded(false);

    let step = 0;
    const totalSteps = 10;
    const targetIdx = ALL_MINI_GAMES.findIndex((g) => g.id === targetMiniGame);

    const timer = window.setInterval(() => {
      step++;
      if (step < totalSteps) {
        setCursorIdx((prev) => (prev + 1) % ALL_MINI_GAMES.length);
        soundEngine.playTick(false);
      } else {
        window.clearInterval(timer);
        setCursorIdx(targetIdx >= 0 ? targetIdx : 0);
        setLanded(true);
        soundEngine.playReady();
        gameFx.burstCenter("gold", 24);
        gameFx.flash("rgba(250, 204, 21, 0.22)");
      }
    }, 85);

    const autoClose = window.setTimeout(() => {
      onComplete();
    }, 1650);

    return () => {
      window.clearInterval(timer);
      window.clearTimeout(autoClose);
    };
  }, [targetMiniGame, roundNumber, onComplete]);

  if (!targetMiniGame) return null;

  const shown = landed
    ? getMiniGameMeta(targetMiniGame)
    : ALL_MINI_GAMES[cursorIdx % ALL_MINI_GAMES.length];

  return (
    <div className="cinematic-backdrop" onClick={onComplete}>
      <div
        className="cinematic-stage role-reveal-card-slam"
        style={{ padding: 20, maxWidth: 420, textAlign: "center" }}
        onClick={(e) => e.stopPropagation()}
      >
        <div className="modal-sunburst" />
        <div style={{ position: "relative", zIndex: 1 }}>
          <span className="badge badge-epic">
            🎡 راند {roundNumber} از {totalRounds}
          </span>

          <div className="roulette-pointer">▼</div>

          <div className={`roulette-slot ${landed ? "roulette-landed" : "roulette-spinning"}`}>
            <div key={shown.id} className="roulette-reel-item">
              {shown.titleFa}
            </div>
            {landed && (
              <div style={{ fontSize: 12, color: "var(--muted)", marginTop: 6, fontWeight: 700 }}>
                {shown.taglineFa}
              </div>
            )}
          </div>

          {landed && twist !== 0 && (
            <div className="twist-banner" style={{ marginBottom: 10 }}>
              {twistLabel}
            </div>
          )}

          <button className="btn btn-secondary" onClick={onComplete}>
            {landed ? "شروع راند 🚀" : "رد کردن"}
          </button>
        </div>
      </div>
    </div>
  );
}
