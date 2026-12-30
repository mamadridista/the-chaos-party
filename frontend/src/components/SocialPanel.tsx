import { useEffect, useState } from "react";
import { soundEngine } from "./GameSoundEngine";
import { socialApi } from "../services/socialApi";
import type { MatchPlayerScoreDto } from "../types/match";
import type {
  MissionType,
  SocialPrivateStateDto,
  SocialPublicStateDto,
} from "../types/social";

interface Props {
  playerId: string;
  isHost: boolean;
  isMatchCompleted: boolean;
  players: MatchPlayerScoreDto[];
  publicState: SocialPublicStateDto;
  privateState: SocialPrivateStateDto | null;
}

const MISSION_BADGE: Record<MissionType, string> = {
  1: "عمومی",
  2: "اجتماعی",
  3: "مخفی",
};

export default function SocialPanel({
  playerId,
  isHost,
  isMatchCompleted,
  players,
  publicState,
  privateState,
}: Props) {
  const [selectedVoteOption, setSelectedVoteOption] = useState<string | null>(null);
  const [spyGlassTarget, setSpyGlassTarget] = useState<string>("");
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);

  // Fix: reset selected Chaos Vote option when entering a new round
  useEffect(() => {
    setSelectedVoteOption(null);
    setError(null);
  }, [publicState.roundNumber, publicState.chaosVote?.roundNumber]);

  if (!publicState.isEnabled) return null;

  const opponents = players.filter((p) => p.playerId !== playerId);
  const myAlliance = publicState.alliances.find((a) => a.memberIds.includes(playerId));
  const myAllies = myAlliance
    ? myAlliance.memberIds
        .map((id, i) => ({ id, name: myAlliance.memberNames[i] }))
        .filter((m) => m.id !== playerId)
    : [];

  const unusedCards = (privateState?.cards ?? []).filter((c) => !c.isUsed);
  const hasShield = publicState.shieldedPlayerIds.includes(playerId);

  async function runAction(fn: () => Promise<unknown>) {
    soundEngine.playClick();
    setError(null);
    setBusy(true);
    try {
      await fn();
    } catch (err) {
      setError(err instanceof Error ? err.message : "خطا");
    } finally {
      setBusy(false);
    }
  }

  return (
    <div style={{ display: "flex", flexDirection: "column", gap: 10 }}>
      {error && <div className="error-box">{error}</div>}

      {/* Chaos Vote */}
      {publicState.chaosVote && !isMatchCompleted && (
        <div className="card card-focus" style={{ padding: 12 }}>
          <div style={{ display: "flex", justifyContent: "space-between", alignItems: "center", marginBottom: 8 }}>
            <strong style={{ fontSize: 13 }}>🌪️ رأی آشوب</strong>
            <span className="badge badge-wait">
              {publicState.chaosVote.votedPlayerIds.length}/{players.length}
            </span>
          </div>

          {publicState.chaosVote.isResolved ? (
            <div className="twist-banner">✅ {publicState.chaosVote.winningOptionLabel}</div>
          ) : (
            <div style={{ display: "flex", flexDirection: "column", gap: 6 }}>
              {publicState.chaosVote.options.map((opt) => {
                const active = selectedVoteOption === opt.code;
                return (
                  <button
                    key={opt.code}
                    className={`btn ${active ? "btn-primary" : "btn-dark"}`}
                    style={{ padding: "8px 10px", fontSize: 12 }}
                    disabled={busy}
                    onClick={() =>
                      runAction(async () => {
                        await socialApi.castChaosVote(publicState.matchId, playerId, opt.code);
                        setSelectedVoteOption(opt.code);
                      })
                    }
                  >
                    {opt.label} {active ? "✓" : ""}
                  </button>
                );
              })}

              {isHost && (
                <button
                  className="btn btn-success"
                  style={{ padding: "9px 10px", fontSize: 12 }}
                  disabled={busy}
                  onClick={() => runAction(() => socialApi.resolveChaosVote(publicState.matchId))}
                >
                  اجرای نتیجه آشوب 🌪️
                </button>
              )}
            </div>
          )}
        </div>
      )}

      {/* Alliances & Betrayal */}
      <div className="card" style={{ padding: 12 }}>
        <div style={{ display: "flex", justifyContent: "space-between", alignItems: "center", marginBottom: 6 }}>
          <strong style={{ fontSize: 13 }}>🤝 اتحادها (راند {publicState.roundNumber})</strong>
          {hasShield && <span className="badge badge-ready">🛡️ سپر</span>}
        </div>
        <div className="score-strip" style={{ marginBottom: myAllies.length > 0 ? 8 : 0 }}>
          {publicState.alliances.map((a) => (
            <span key={a.allianceId} className="score-pill">
              <strong style={{ color: "#fde68a" }}>{a.name}:</strong>
              <span>{a.memberNames.join(" + ")}</span>
            </span>
          ))}
        </div>

        {!isMatchCompleted && myAllies.length > 0 && !privateState?.hasUsedBetrayalInMatch && (
          <div style={{ display: "flex", gap: 6, flexWrap: "wrap" }}>
            {myAllies.map((ally) => (
              <button
                key={ally.id}
                className="btn btn-danger"
                style={{ padding: "8px 10px", fontSize: 12 }}
                disabled={busy}
                onClick={() => runAction(() => socialApi.betray(publicState.matchId, playerId, ally.id))}
              >
                🗡️ خیانت به {ally.name} (+30 CP)
              </button>
            ))}
          </div>
        )}
      </div>

      {/* Power Cards & Round Challenge */}
      {privateState && (
        <div className="card" style={{ padding: 12 }}>
          <div style={{ display: "flex", justifyContent: "space-between", alignItems: "center", marginBottom: 8 }}>
            <strong style={{ fontSize: 13 }}>🃏 کارت‌های قدرت ({unusedCards.length}/2)</strong>
            {privateState.hasUsedCardThisRound && (
              <span className="badge badge-wait">مصرف شد</span>
            )}
          </div>

          {unusedCards.length > 0 && (
            <div style={{ display: "flex", flexDirection: "column", gap: 6, marginBottom: 8 }}>
              {unusedCards.map((card) => (
                <div key={card.cardId} className="player-tile" style={{ padding: "8px 10px" }}>
                  <div style={{ display: "flex", justifyContent: "space-between", alignItems: "center", gap: 6 }}>
                    <strong style={{ fontSize: 12, color: "#d8b4fe" }}>{card.cardName}</strong>
                    {!isMatchCompleted && (
                      <button
                        className="taunt-chip"
                        disabled={busy || privateState.hasUsedCardThisRound || privateState.isJailed}
                        onClick={() =>
                          runAction(() =>
                            socialApi.useCard(
                              publicState.matchId,
                              playerId,
                              card.cardId,
                              card.cardType === 3 && spyGlassTarget ? spyGlassTarget : undefined
                            )
                          )
                        }
                      >
                        اجرا 🃏
                      </button>
                    )}
                  </div>
                  <div style={{ fontSize: 11, color: "var(--muted)" }}>{card.description}</div>
                  {card.cardType === 3 && opponents.length > 0 && (
                    <select
                      className="input"
                      style={{ marginTop: 6, marginBottom: 0, padding: 6, fontSize: 12 }}
                      value={spyGlassTarget}
                      onChange={(e) => setSpyGlassTarget(e.target.value)}
                    >
                      <option value="">هدف تصادفی</option>
                      {opponents.map((op) => (
                        <option key={op.playerId} value={op.playerId}>
                          {op.displayName}
                        </option>
                      ))}
                    </select>
                  )}
                </div>
              ))}
            </div>
          )}

          {privateState.activeMission && (
            <div className="player-tile" style={{ padding: "8px 10px" }}>
              <div style={{ display: "flex", justifyContent: "space-between", alignItems: "center" }}>
                <strong style={{ fontSize: 12 }}>
                  🎯 چالش راند ({MISSION_BADGE[privateState.activeMission.type]})
                </strong>
                <span className="badge badge-ready">+{privateState.activeMission.rewardCp} CP</span>
              </div>
              <div style={{ fontSize: 12 }}>{privateState.activeMission.title}</div>
              {privateState.activeMission.status === 2 ? (
                <span style={{ fontSize: 11, color: "#86efac", fontWeight: 700 }}>✅ تکمیل شد</span>
              ) : (
                !isMatchCompleted &&
                privateState.activeMission.status === 1 && (
                  <button
                    className="btn btn-success"
                    style={{ padding: "7px 10px", fontSize: 12, marginTop: 4 }}
                    disabled={busy}
                    onClick={() => runAction(() => socialApi.completeMission(publicState.matchId, playerId))}
                  >
                    ثبت تکمیل ✓
                  </button>
                )
              )}
            </div>
          )}

          {privateState.privateInsights.length > 0 && (
            <div style={{ marginTop: 8, fontSize: 11, color: "#bae6fd" }}>
              {privateState.privateInsights.slice(0, 3).map((line, idx) => (
                <div key={idx}>• {line}</div>
              ))}
            </div>
          )}
        </div>
      )}
    </div>
  );
}
