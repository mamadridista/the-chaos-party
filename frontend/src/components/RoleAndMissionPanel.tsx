import { useState } from "react";
import { CartoonAvatar } from "./CartoonAvatars";
import { soundEngine } from "./GameSoundEngine";
import { matchApi } from "../services/matchApi";
import type { PermanentRolePrivateDto } from "../types/arcade";
import type { MatchPlayerScoreDto } from "../types/match";

interface Props {
  playerId: string;
  players: MatchPlayerScoreDto[];
  roleState: PermanentRolePrivateDto;
  onRoleUpdated: (updated: PermanentRolePrivateDto) => void;
}

export default function RoleAndMissionPanel({
  playerId,
  players,
  roleState,
  onRoleUpdated,
}: Props) {
  const [selectedTarget, setSelectedTarget] = useState<string>("");
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const validTargets = roleState.canTargetSelf
    ? players
    : players.filter((p) => p.playerId !== playerId);

  async function handleUsePower() {
    if (roleState.requiresTarget && !selectedTarget) {
      setError("اول یک بازیکن هدف را انتخاب کن.");
      return;
    }
    soundEngine.playReady();
    setError(null);
    setBusy(true);
    try {
      const updated = await matchApi.usePermanentRolePower(
        roleState.matchId,
        playerId,
        roleState.requiresTarget ? selectedTarget : undefined
      );
      onRoleUpdated(updated);
      setSelectedTarget("");
    } catch (err) {
      setError(err instanceof Error ? err.message : "خطا در اجرای قدرت نقش");
    } finally {
      setBusy(false);
    }
  }

  return (
    <div style={{ display: "flex", flexDirection: "column", gap: 10 }}>
      {error && <div className="error-box">{error}</div>}

      <div className="role-card-hero">
        <CartoonAvatar
          characterId={roleState.characterKey}
          size={72}
          mood={roleState.isPartyFeverActive ? "happy" : "idle"}
        />
        <div style={{ flex: 1, minWidth: 0 }}>
          <div style={{ display: "flex", alignItems: "center", gap: 6, flexWrap: "wrap" }}>
            <strong style={{ fontSize: 15, color: "#fde68a" }}>{roleState.characterNameFa}</strong>
            <span className="badge badge-epic">{roleState.roleTitleFa}</span>
            <span className="badge badge-wait">
              شارژ: {roleState.usesRemaining}/{roleState.maxUses}
            </span>
          </div>
          <div style={{ fontSize: 12, color: "#e2e8f0", marginTop: 4 }}>
            <strong>⚡ {roleState.powerNameFa}:</strong> {roleState.powerDescriptionFa}
          </div>
          <div style={{ fontSize: 11, color: "var(--muted)", marginTop: 3 }}>
            <strong>✨ {roleState.passiveNameFa}:</strong> {roleState.passiveDescriptionFa}
          </div>
          {roleState.isPartyFeverActive && (
            <span className="badge badge-ready" style={{ marginTop: 5 }}>
              🔥 تب هیجان فعال (+15 CP این راند)
            </span>
          )}
        </div>
      </div>

      {roleState.nextMiniGamePreviewFa && (
        <div className="twist-banner">
          🦉 مینی‌گیم راند بعدی: <strong>{roleState.nextMiniGamePreviewFa}</strong>
        </div>
      )}

      {roleState.canUseThisRound ? (
        <div className="card" style={{ padding: 12 }}>
          {roleState.requiresTarget && (
            <select
              className="input"
              value={selectedTarget}
              onChange={(e) => setSelectedTarget(e.target.value)}
            >
              <option value="">-- انتخاب بازیکن هدف --</option>
              {validTargets.map((p) => (
                <option key={p.playerId} value={p.playerId}>
                  {p.displayName} {p.playerId === playerId ? "(خودم)" : ""} {p.hasCrown ? "👑" : ""}
                </option>
              ))}
            </select>
          )}
          <button
            className="btn btn-primary"
            disabled={busy || (roleState.requiresTarget && !selectedTarget)}
            onClick={handleUsePower}
          >
            ⚡ فعال‌سازی «{roleState.powerNameFa}»
          </button>
        </div>
      ) : (
        <div style={{ fontSize: 12, color: "var(--muted)", textAlign: "center" }}>
          {roleState.usesRemaining <= 0
            ? "شارژ قدرت نقشت در این مسابقه تمام شده است."
            : "قدرت نقش در زمان فعال بودن مینی‌گیم (یک بار در هر راند) قابل استفاده است."}
        </div>
      )}

      <div className="mission-box">
        <div style={{ display: "flex", justifyContent: "space-between", alignItems: "center", marginBottom: 4 }}>
          <strong style={{ color: "#7dd3fc", fontSize: 13 }}>🎯 {roleState.missionTitleFa}</strong>
          <span className="badge badge-ready">+{roleState.missionRewardCp} CP</span>
        </div>
        <div style={{ fontSize: 12, color: "#e0f2fe" }}>{roleState.missionDescriptionFa}</div>
      </div>

      {roleState.privateIntel.length > 0 && (
        <div className="card" style={{ padding: 12 }}>
          <strong style={{ display: "block", marginBottom: 4, fontSize: 12, color: "var(--muted)" }}>
            گزارش‌های محرمانه تو
          </strong>
          {roleState.privateIntel.slice(0, 6).map((line, idx) => (
            <div key={idx} style={{ fontSize: 12, color: "#bae6fd", marginTop: 3 }}>
              • {line}
            </div>
          ))}
        </div>
      )}
    </div>
  );
}
