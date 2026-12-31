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

const SAFETY_CLOSE_SECONDS = 12;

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
    const [countdown, setCountdown] = useState(SAFETY_CLOSE_SECONDS);

    useEffect(() => {
        if (!targetMiniGame) return;
        setLanded(false);
        setCountdown(SAFETY_CLOSE_SECONDS);

        let step = 0;
        const totalSteps = 10;
        const targetIdx = ALL_MINI_GAMES.findIndex((g) => g.id === targetMiniGame);

        const spinTimer = window.setInterval(() => {
            step++;
            if (step < totalSteps) {
                setCursorIdx((prev) => (prev + 1) % ALL_MINI_GAMES.length);
                soundEngine.playTick(false);
            } else {
                window.clearInterval(spinTimer);
                setCursorIdx(targetIdx >= 0 ? targetIdx : 0);
                setLanded(true);
                soundEngine.playReady();
                gameFx.burstCenter("gold", 24);
                gameFx.flash("rgba(250, 204, 21, 0.22)");
            }
        }, 85);

        return () => {
            window.clearInterval(spinTimer);
        };
    }, [targetMiniGame, roundNumber]);

    useEffect(() => {
        if (!targetMiniGame || !landed) return;

        const id = window.setInterval(() => {
            setCountdown((prev) => {
                if (prev <= 1) {
                    window.clearInterval(id);
                    onComplete();
                    return 0;
                }
                return prev - 1;
            });
        }, 1000);

        return () => window.clearInterval(id);
    }, [targetMiniGame, landed, onComplete]);

    if (!targetMiniGame) return null;

    const shown = landed
        ? getMiniGameMeta(targetMiniGame)
        : ALL_MINI_GAMES[cursorIdx % ALL_MINI_GAMES.length];

    return (
        <div className= "cinematic-backdrop" onClick = { landed? onComplete: undefined } >
            <div
        className="cinematic-stage role-reveal-card-slam"
    style = {{ padding: 20, maxWidth: 420, textAlign: "center" }
}
onClick = {(e) => e.stopPropagation()}
      >
    <div className="modal-sunburst" />
        <div style={ { position: "relative", zIndex: 1 } }>
            <span className="badge badge-epic" >
            🎡 راند { roundNumber } از { totalRounds }
</span>

    < div className = "roulette-pointer" >▼</div>

        < div className = {`roulette-slot ${landed ? "roulette-landed" : "roulette-spinning"}`}>
            <div key={ shown.id } className = "roulette-reel-item" >
            { shown.titleFa }
                </div>
                </div>

{
    landed && (
        <div
              style={
        {
            margin: "12px 0",
                padding: "10px 12px",
                    borderRadius: 12,
                        background: "rgba(15, 23, 42, 0.75)",
                            border: "1px solid rgba(148, 163, 184, 0.25)",
                                fontSize: 13,
                                    lineHeight: 1.7,
                                        color: "#f8fafc",
                                            fontWeight: 600,
              }
    }
            >
              📖 { shown.taglineFa }
    </div>
          )
}

{
    landed && twist !== 0 && (
        <div className="twist-banner" style = {{ marginBottom: 12 }
}>
{ twistLabel }
    </div>
          )}

<button
            type="button"
className = "btn btn-primary"
style = {{ width: "100%" }}
onClick = {() => {
    soundEngine.playClick();
    onComplete();
}}
          >
    { landed? `فهمیدم، بزن بریم 🚀 (${countdown})` : "رد کردن چرخونه"}
</button>
    </div>
    </div>
    </div>
  );
}