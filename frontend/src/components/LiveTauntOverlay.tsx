import { useState } from "react";
import { CartoonAvatar } from "./CartoonAvatars";
import { soundEngine } from "./GameSoundEngine";
import { matchApi } from "../services/matchApi";
import type { LiveTauntDto } from "../types/arcade";

const QUICK_TAUNTS = [
  "دروغ میگی! 😂",
  "بهت اعتماد دارم 🤝",
  "ای خائن! 🗡️",
  "من بی‌گناهم 😇",
  "مراقب تاج باش 👑",
  "همش نقشه بود! 🧠",
];

export function LiveTauntToasts({ taunts }: { taunts: LiveTauntDto[] }) {
  if (taunts.length === 0) return null;

  return (
    <div className="taunt-toast-stack">
      {taunts.map((t, idx) => (
        <div key={`${t.playerId}-${t.sentAtUtc}-${idx}`} className="taunt-toast">
          {t.characterKey !== "mystery" ? (
            <CartoonAvatar characterId={t.characterKey} size={34} mood="happy" />
          ) : (
            <span className="mystery-avatar-circle" style={{ width: 32, height: 32, fontSize: 14 }}>
              💬
            </span>
          )}
          <div>
            <span style={{ opacity: 0.8, fontSize: 11 }}>{t.displayName}: </span>
            <span>{t.message}</span>
          </div>
        </div>
      ))}
    </div>
  );
}

export function QuickTauntBar({
  matchId,
  playerId,
}: {
  matchId: string;
  playerId: string;
}) {
  const [cooldown, setCooldown] = useState(false);

  async function fire(msg: string) {
    if (cooldown) return;
    soundEngine.playClick();
    setCooldown(true);
    try {
      await matchApi.sendTaunt(matchId, playerId, msg);
    } catch {
      // ignore
    } finally {
      window.setTimeout(() => setCooldown(false), 1800);
    }
  }

  return (
    <div className="app-shell" style={{ paddingTop: 0, paddingBottom: 0 }}>
      <div className="taunt-bar">
        {QUICK_TAUNTS.map((msg) => (
          <button
            key={msg}
            type="button"
            className="taunt-chip"
            disabled={cooldown}
            onClick={() => fire(msg)}
          >
            {msg}
          </button>
        ))}
      </div>
    </div>
  );
}
