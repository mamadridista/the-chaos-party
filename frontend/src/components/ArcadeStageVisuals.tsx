import { useEffect } from "react";
import { gameFx } from "./gameFx";
import type {
  ArcadePrivateSnapshot,
  ArcadePublicStateDto,
} from "../types/arcade";

interface StageProps {
  playerId: string;
  publicState: ArcadePublicStateDto;
  privateState: ArcadePrivateSnapshot | null;
  selectedTarget?: string;
  onSelectTarget?: (targetId: string) => void;
  onQuickAction?: (payload: { choice?: string; targetPlayerId?: string }) => void;
  busy?: boolean;
}

function getInitial(name: string): string {
  return (name || "?").trim().slice(0, 1);
}

export default function ArcadeStageVisuals({
  playerId,
  publicState,
  privateState,
  selectedTarget,
  onSelectTarget,
  onQuickAction,
  busy = false,
}: StageProps) {
  const s = publicState.state;
  const players = publicState.players;
  const nameOf = (id: string) =>
    players.find((p) => p.playerId === id)?.displayName ?? "بازیکن";

  // Trigger dramatic FX on explosions & major reveals (purely visual!)
  useEffect(() => {
    if (s.phaseCode === "BOOM") {
      gameFx.burstCenter("danger", 36);
      gameFx.flash("rgba(239, 68, 68, 0.36)");
      gameFx.shake("hard");
    } else if (s.phaseCode === "REVEAL" || s.phaseCode === "VERDICT" || s.phaseCode === "RESOLVE" || s.phaseCode === "RESULT") {
      gameFx.burstCenter("gold", 22);
      gameFx.flash("rgba(250, 204, 21, 0.18)");
    } else if (s.phaseCode === "RAID_END") {
      const busted = s.highlights.some((h) => h.includes("پلیس"));
      gameFx.burstCenter(busted ? "danger" : "gold", 28);
      if (busted) {
        gameFx.flash("rgba(239, 68, 68, 0.3)");
        gameFx.shake("hard");
      }
    }
  }, [s.phaseCode, s.subRound, s.highlights]);

  // ------------------------------------------------------------------
  // 4. SPLIT OR STEAL — High-Stakes Emerald Felt Duel Table
  // ------------------------------------------------------------------
  if (s.gameKind === 4) {
    const myPair = s.pairs.find((g) => g.memberIds.includes(playerId)) ?? s.pairs[0];
    const opponents = (myPair?.memberIds ?? []).filter((id) => id !== playerId);
    const iLocked = s.submittedPlayerIds.includes(playerId);
    const isReveal = s.phaseCode === "REVEAL" || s.isCompleted;

    return (
      <div className="stage-board stage-duel-table">
        <div className="stage-rays-bg" />
        <div className="duel-tension-arc" />

        <div className="duel-row-top">
          {opponents.map((opId) => {
            const opLocked = s.submittedPlayerIds.includes(opId);
            return (
              <div key={opId} className={`duel-seat ${opLocked ? "locked" : "thinking"}`}>
                <div className="seat-ring">
                  <span>{getInitial(nameOf(opId))}</span>
                  {opLocked && !isReveal && <span className="seat-lock-stamp">🔒</span>}
                </div>
                <strong className="seat-name">{nameOf(opId)}</strong>
                <span className="seat-pill">
                  {isReveal ? "👀 افشا!" : opLocked ? "قفل کرد" : "در حال فکر..."}
                </span>
              </div>
            );
          })}
        </div>

        <div className={`duel-center-pot ${isReveal ? "pot-pop" : ""}`}>
          <div className="pot-glow" />
          <div className="pot-chest">💰</div>
          <div className="pot-amount">100</div>
          <div className="pot-legend">
            <span>🤝 +55</span>
            <span>🗡️ +95</span>
            <span>💥 +5</span>
          </div>
        </div>

        <div className="duel-row-bottom">
          <div className={`duel-seat mine ${iLocked ? "locked" : ""}`}>
            <div className="seat-ring mine">
              <span>{getInitial(nameOf(playerId))}</span>
              {iLocked && !isReveal && <span className="seat-lock-stamp">✓</span>}
            </div>
            <strong className="seat-name">تو ({nameOf(playerId)})</strong>
            <span className="seat-pill">
              {privateState?.currentSubmissionLabel ?? (iLocked ? "🔒 قفل شد" : "⚡ نوبت انتخاب")}
            </span>
          </div>
        </div>
      </div>
    );
  }

  // ------------------------------------------------------------------
  // 14. POISONED CHALICE — Velvet Duel Table + Animated SVG Bubbling Chalices
  // ------------------------------------------------------------------
  if (s.gameKind === 14) {
    const myDuel = s.pairs.find((g) => g.memberIds.includes(playerId));
    const opponentId = myDuel?.memberIds.find((id) => id !== playerId);
    const isReveal = s.phaseCode === "REVEAL" || s.isCompleted;
    const isTaste = s.phaseCode === "TASTE";

    return (
      <div className="stage-board stage-chalice-table">
        <div className="stage-rays-bg purple" />

        {opponentId ? (
          <div className="duel-row-top">
            <div className="duel-seat">
              <div className="seat-ring">
                <span>{getInitial(nameOf(opponentId))}</span>
              </div>
              <strong className="seat-name">{nameOf(opponentId)}</strong>
            </div>
            {isTaste && privateState?.secretTitle && (
              <div className="comic-speech-bubble bubble-pop">{privateState.secretTitle}</div>
            )}
          </div>
        ) : (
          <div className="duel-row-top">
            <span className="badge badge-wait">👑 استراحت سلطنتی (+40)</span>
          </div>
        )}

        <div className="chalice-arena">
          <div className={`chalice-cup ${isReveal ? "chalice-tilt" : "chalice-float"}`}>
            <svg viewBox="0 0 80 104" className="chalice-svg">
              <defs>
                <linearGradient id="goldCup1" x1="0" y1="0" x2="1" y2="1">
                  <stop offset="0%" stopColor="#fef08a" />
                  <stop offset="50%" stopColor="#f59e0b" />
                  <stop offset="100%" stopColor="#92400e" />
                </linearGradient>
              </defs>
              <circle cx="34" cy="14" r="3" fill="#38bdf8" className="potion-bubble b1" />
              <circle cx="46" cy="10" r="2.3" fill="#bae6fd" className="potion-bubble b2" />
              <ellipse cx="40" cy="28" rx="22" ry="7" fill="#0ea5e9" opacity="0.88" />
              <path d="M18,28 C18,56 30,62 40,62 C50,62 62,56 62,28 Z" fill="url(#goldCup1)" stroke="#09081a" strokeWidth="3" />
              <path d="M24,33 C25,46 31,52 36,54" fill="none" stroke="rgba(255,255,255,0.45)" strokeWidth="2.5" strokeLinecap="round" />
              <rect x="35" y="62" width="10" height="18" fill="url(#goldCup1)" stroke="#09081a" strokeWidth="2.5" />
              <ellipse cx="40" cy="84" rx="18" ry="6" fill="url(#goldCup1)" stroke="#09081a" strokeWidth="3" />
            </svg>
            <span className="chalice-tag">جام حریف</span>
          </div>

          <div className="chalice-vs">🔄</div>

          <div className={`chalice-cup mine ${isReveal ? "chalice-tilt-right" : "chalice-float-alt"}`}>
            <svg viewBox="0 0 80 104" className="chalice-svg">
              <defs>
                <linearGradient id="goldCup2" x1="0" y1="0" x2="1" y2="1">
                  <stop offset="0%" stopColor="#f5d0fe" />
                  <stop offset="50%" stopColor="#a855f7" />
                  <stop offset="100%" stopColor="#581c87" />
                </linearGradient>
              </defs>
              <circle cx="36" cy="13" r="3.2" fill="#4ade80" className="potion-bubble b2" />
              <circle cx="47" cy="15" r="2.2" fill="#bbf7d0" className="potion-bubble b1" />
              <ellipse cx="40" cy="28" rx="22" ry="7" fill="#22c55e" opacity="0.88" />
              <path d="M18,28 C18,56 30,62 40,62 C50,62 62,56 62,28 Z" fill="url(#goldCup2)" stroke="#09081a" strokeWidth="3" />
              <path d="M24,33 C25,46 31,52 36,54" fill="none" stroke="rgba(255,255,255,0.45)" strokeWidth="2.5" strokeLinecap="round" />
              <rect x="35" y="62" width="10" height="18" fill="url(#goldCup2)" stroke="#09081a" strokeWidth="2.5" />
              <ellipse cx="40" cy="84" rx="18" ry="6" fill="url(#goldCup2)" stroke="#09081a" strokeWidth="3" />
            </svg>
            <span className="chalice-tag">جام جلوی تو</span>
          </div>
        </div>

        <div className="duel-row-bottom">
          <span className="badge badge-epic">
            {privateState?.roleInGameLabel ?? "🍷 دوئل جام زهر"}
          </span>
        </div>
      </div>
    );
  }

  // ------------------------------------------------------------------
  // 5. HOT POTATO — Cartoon Sizzling SVG Bomb Ring!
  // ------------------------------------------------------------------
  if (s.gameKind === 5) {
    const holderId = s.activeActorIds[0];
    const isBoom = s.phaseCode === "BOOM";
    const danger = s.meterValue ?? 0;
    const isMyBomb = holderId === playerId && !isBoom && !s.isCompleted;
    const validTargets = privateState?.validTargetPlayerIds ?? [];

    return (
      <div className={`stage-board stage-bomb-ring ${isBoom ? "stage-shake-boom" : ""}`}>
        <div className={`bomb-heat-pulse ${danger > 60 ? "hot" : ""}`} />
        <div className="bomb-ring-wrap">
          <div className={`bomb-center ${isBoom ? "bomb-exploded" : danger > 65 ? "bomb-critical" : "bomb-ticking"}`}>
            {isBoom ? (
              <div className="comic-boom-star">💥</div>
            ) : (
              <svg viewBox="0 0 96 96" className="cartoon-bomb-svg">
                <path d="M56,24 C66,12 76,12 80,20" fill="none" stroke="#d97706" strokeWidth="4.5" strokeLinecap="round" />
                <circle cx="81" cy="21" r="7" fill="#fde047" className="fuse-spark" />
                <circle cx="81" cy="21" r="3.5" fill="#ef4444" className="fuse-spark" />
                <rect x="40" y="22" width="16" height="10" rx="3" fill="#475569" stroke="#09081a" strokeWidth="3" />
                <circle cx="48" cy="56" r="28" fill="#1e293b" stroke="#09081a" strokeWidth="4" />
                <ellipse cx="38" cy="46" rx="8" ry="5" fill="rgba(255,255,255,0.28)" transform="rotate(-30 38 46)" />
                <text x="48" y="64" textAnchor="middle" fontSize="22" fontWeight="900" fill={danger > 65 ? "#f87171" : "#facc15"}>
                  !
                </text>
              </svg>
            )}
            <div className="bomb-sub">
              {isBoom ? "بوووم!" : isMyBomb ? "سریع پرت کن!" : nameOf(holderId)}
            </div>
          </div>

          {players.map((pl, idx) => {
            const angle = (idx / Math.max(1, players.length)) * Math.PI * 2 - Math.PI / 2;
            const leftPct = 50 + Math.cos(angle) * 39;
            const topPct = 50 + Math.sin(angle) * 38;
            const isHolder = pl.playerId === holderId;
            const canPassTo = isMyBomb && validTargets.includes(pl.playerId) && !busy;

            return (
              <button
                key={pl.playerId}
                type="button"
                disabled={!canPassTo}
                onClick={() => {
                  if (canPassTo && onQuickAction) {
                    onQuickAction({ targetPlayerId: pl.playerId, choice: "پاس سریع ⚡" });
                  }
                }}
                className={`ring-node ${isHolder ? "is-holder" : ""} ${canPassTo ? "is-clickable" : ""}`}
                style={{ left: `${leftPct}%`, top: `${topPct}%` }}
              >
                <span className="ring-avatar">
                  {isHolder ? (isBoom ? "💀" : "💣") : getInitial(pl.displayName)}
                </span>
                <span className="ring-label">{pl.displayName}</span>
              </button>
            );
          })}
        </div>
        {isMyBomb && (
          <div className="stage-tap-hint">👆 روی هر بازیکن ضربه بزن تا بمب رو پرت کنی!</div>
        )}
      </div>
    );
  }

  // ------------------------------------------------------------------
  // 15. OVERLOADED ELEVATOR — Animated Shaft Speedlines & Tension Cables!
  // ------------------------------------------------------------------
  if (s.gameKind === 15) {
    const cap = Math.max(2, players.length - 2);
    const isReveal = s.phaseCode === "REVEAL" || s.isCompleted;
    const crashed = isReveal && s.highlights.some((h) => h.includes("پاره"));

    return (
      <div className={`stage-board stage-elevator ${crashed ? "stage-shake-boom" : ""}`}>
        <div className="elevator-shaft-lines" />
        <div className={`elevator-cables ${crashed ? "cables-snapped" : "cables-strain"}`}>
          <span className="cable-line" />
          <span className="cable-line" />
        </div>

        <div className={`elevator-cabin ${crashed ? "cabin-dropped" : "cabin-sway"}`}>
          <div className="elevator-top-led">
            <span>{crashed ? "🚨 کابل پاره شد!" : `🛗 ظرفیت: ${cap}`}</span>
            <span>{s.submittedPlayerIds.length}/{players.length}</span>
          </div>

          <div className="elevator-slots">
            {Array.from({ length: cap }, (_, i) => (
              <span
                key={i}
                className={`elev-slot ${i < s.submittedPlayerIds.length ? "filled" : ""}`}
              >
                {crashed ? "💥" : i < s.submittedPlayerIds.length ? "👤" : "○"}
              </span>
            ))}
          </div>

          <div className="elevator-payout-row">
            <span>🛗 داخل +65</span>
            <span>🪂 بیرون +20 / +40</span>
          </div>
        </div>
      </div>
    );
  }

  // ------------------------------------------------------------------
  // 10. HEIST CREW — Animated Bank Vault Gear + Dual Sweeping Police Sirens!
  // ------------------------------------------------------------------
  if (s.gameKind === 10) {
    const risk = s.meterValue ?? 15;
    const busted = s.phaseCode === "RAID_END" && s.highlights.some((h) => h.includes("پلیس"));

    return (
      <div className={`stage-board stage-vault ${busted ? "stage-shake-boom" : ""}`}>
        <div className={`siren-sweep-bg ${risk >= 50 || busted ? "intense" : ""}`} />
        <div className="siren-row">
          <span className={`siren-light red ${risk >= 50 || busted ? "fast" : ""}`} />
          <span className="badge badge-wait" style={{ fontSize: 12 }}>
            🚔 خطر پلیس: {risk}%
          </span>
          <span className={`siren-light blue ${risk >= 50 || busted ? "fast" : ""}`} />
        </div>

        <div className="vault-door-wrap">
          <div className={`vault-wheel ${busted ? "" : "wheel-spin"}`}>
            <span>{busted ? "🚔" : "🏦"}</span>
          </div>
          <div className="vault-gold-stack">
            <div style={{ fontSize: 20, fontWeight: 900, color: "#fef08a" }}>
              {s.promptTitle.split("|")[0]}
            </div>
            <div style={{ fontSize: 11, color: "var(--muted)" }}>
              داخل گاوصندوق: {s.activeActorIds.length} نفر
            </div>
          </div>
        </div>

        <div className="vault-crew-row">
          {s.publicItems.map((it) => (
            <span
              key={it.id}
              className={`crew-chip ${it.highlighted ? "inside" : "escaped"}`}
            >
              {it.highlighted ? "🎭" : "🏃"} {it.title}
            </span>
          ))}
        </div>
      </div>
    );
  }

  // ------------------------------------------------------------------
  // 11. MEXICAN STANDOFF — Wild-West Sunset Ring + Rotating Crosshair!
  // ------------------------------------------------------------------
  if (s.gameKind === 11) {
    const canAim = privateState?.canActNow && !s.isCompleted;
    const validTargets = privateState?.validTargetPlayerIds ?? [];

    return (
      <div className="stage-board stage-standoff">
        <div className="stage-rays-bg gold" />
        <div className="bomb-ring-wrap">
          <div className="standoff-pot">
            <div className="pot-chest" style={{ fontSize: 34 }}>💰</div>
            <strong style={{ color: "#fef08a", fontSize: 15 }}>150</strong>
          </div>

          {players.map((pl, idx) => {
            const angle = (idx / Math.max(1, players.length)) * Math.PI * 2 - Math.PI / 2;
            const leftPct = 50 + Math.cos(angle) * 39;
            const topPct = 50 + Math.sin(angle) * 38;
            const isTargetable = canAim && validTargets.includes(pl.playerId);
            const isLocked = s.submittedPlayerIds.includes(pl.playerId);
            const isSelected = selectedTarget === pl.playerId;

            return (
              <button
                key={pl.playerId}
                type="button"
                disabled={!isTargetable}
                onClick={() => {
                  if (isTargetable && onSelectTarget) onSelectTarget(pl.playerId);
                }}
                className={`ring-node ${isSelected ? "is-targeted" : ""} ${isTargetable ? "is-clickable" : ""}`}
                style={{ left: `${leftPct}%`, top: `${topPct}%` }}
              >
                <span className="ring-avatar">
                  {isSelected ? "🎯" : isLocked ? "🔒" : getInitial(pl.displayName)}
                </span>
                <span className="ring-label">{pl.displayName}</span>
              </button>
            );
          })}
        </div>
        {canAim && (
          <div className="stage-tap-hint">
            {selectedTarget
              ? `🎯 هدف قفل شد: ${nameOf(selectedTarget)}`
              : "👆 برای شلیک روی یک بازیکن بزن یا غارت/سپر بزن"}
          </div>
        )}
      </div>
    );
  }

  // ------------------------------------------------------------------
  // 6. BLIND AUCTION — Sweeping Dual Spotlights & Glowing Mystery Crate!
  // ------------------------------------------------------------------
  if (s.gameKind === 6) {
    const isReveal = s.phaseCode === "REVEAL" || s.isCompleted;
    return (
      <div className="stage-board stage-auction">
        <div className="spotlight-beam beam-left" />
        <div className="spotlight-beam beam-right" />
        <div className={`auction-crate ${isReveal ? "crate-open" : "crate-float"}`}>
          {isReveal ? "✨📦✨" : "📦"}
        </div>
        <strong style={{ fontSize: 15, color: "#fef08a", textAlign: "center", position: "relative", zIndex: 1 }}>
          {s.promptTitle}
        </strong>
        <div style={{ fontSize: 12, color: "var(--muted)", textAlign: "center", position: "relative", zIndex: 1 }}>
          {s.promptBody}
        </div>
        <div className="vault-crew-row" style={{ marginTop: 8, position: "relative", zIndex: 1 }}>
          {s.publicItems.map((it) => (
            <span key={it.id} className="crew-chip inside">
              {it.title}: <strong>{it.subtitle.replace("ژتون باقی‌مانده: ", "")}🪙</strong>
            </span>
          ))}
        </div>
      </div>
    );
  }

  // ------------------------------------------------------------------
  // 7. SHERIFF & SMUGGLER — Customs Desk + Animated X-Ray Scanner Line!
  // ------------------------------------------------------------------
  if (s.gameKind === 7) {
    const sheriffId =
      s.phaseCode === "INSPECT"
        ? s.activeActorIds[0]
        : players.find((p) => !s.activeActorIds.includes(p.playerId))?.playerId;
    const canInspect = privateState?.canActNow && privateState.inputMode === "TARGET_MULTI_OR_PASS";

    return (
      <div className="stage-board stage-customs">
        {s.phaseCode === "INSPECT" && <div className="customs-laser-scan" />}
        <div className="duel-row-top">
          <div className="duel-seat mine">
            <div className="seat-ring mine"><span>🤠</span></div>
            <strong className="seat-name">کلانتر: {sheriffId ? nameOf(sheriffId) : "..."}</strong>
          </div>
        </div>

        <div className="suitcase-grid">
          {players
            .filter((pl) => pl.playerId !== sheriffId)
            .map((pl) => {
              const packed = s.submittedPlayerIds.includes(pl.playerId);
              const inspectable = canInspect && !busy;
              return (
                <button
                  key={pl.playerId}
                  type="button"
                  disabled={!inspectable}
                  onClick={() => {
                    if (inspectable && onQuickAction) {
                      onQuickAction({ targetPlayerId: pl.playerId });
                    }
                  }}
                  className={`suitcase-card ${packed ? "ready" : ""} ${inspectable ? "inspectable" : ""}`}
                >
                  <span className="suitcase-icon">
                    {s.phaseCode === "INSPECT" && packed ? "🔍" : "🧳"}
                  </span>
                  <strong style={{ fontSize: 12 }}>{pl.displayName}</strong>
                  <span style={{ fontSize: 10, color: "var(--muted)" }}>
                    {s.phaseCode === "PACK" ? (packed ? "آماده ✓" : "بستن...") : inspectable ? "تفتیش 👆" : "در صف"}
                  </span>
                </button>
              );
            })}
        </div>
      </div>
    );
  }

  // ------------------------------------------------------------------
  // 8. MINORITY RULE — Electric Blue vs Fiery Red Comic Clash!
  // ------------------------------------------------------------------
  if (s.gameKind === 8) {
    const optA = s.publicChoices[0];
    const optB = s.publicChoices[1];
    const canVote = privateState?.canActNow && !busy;
    return (
      <div className="stage-board stage-minority">
        <div style={{ fontSize: 15, fontWeight: 900, color: "#fef08a", textAlign: "center", marginBottom: 12 }}>
          {s.promptTitle}
        </div>
        <div className="vs-split-row">
          <button
            type="button"
            disabled={!canVote}
            onClick={() => canVote && onQuickAction?.({ choice: "A" })}
            className="vs-card blue"
          >
            <strong style={{ fontSize: 15 }}>{optA?.label ?? "گزینه ۱"}</strong>
            <span style={{ fontSize: 11, opacity: 0.9 }}>اقلیت = +60</span>
          </button>
          <div className="vs-badge vs-pulse">VS</div>
          <button
            type="button"
            disabled={!canVote}
            onClick={() => canVote && onQuickAction?.({ choice: "B" })}
            className="vs-card red"
          >
            <strong style={{ fontSize: 15 }}>{optB?.label ?? "گزینه ۲"}</strong>
            <span style={{ fontSize: 11, opacity: 0.9 }}>اقلیت = +60</span>
          </button>
        </div>
      </div>
    );
  }

  // ------------------------------------------------------------------
  // 9. CHAOS COURT — Animated Judge Gavel + Defendant Podiums!
  // ------------------------------------------------------------------
  if (s.gameKind === 9) {
    const pair = s.pairs[0]?.memberIds ?? [];
    const canVote = privateState?.canActNow && privateState.inputMode === "TARGET" && !busy;
    return (
      <div className="stage-board stage-court">
        <div style={{ textAlign: "center", marginBottom: 10 }}>
          <span className="gavel-bounce">👨‍⚖️</span>
          <div style={{ fontSize: 14, fontWeight: 900, color: "#fef08a", marginTop: 2 }}>{s.promptTitle}</div>
        </div>

        <div className="court-stands">
          {pair.map((defId, idx) => {
            const defItem = s.publicItems.find((it) => it.id === defId);
            return (
              <div key={defId} className="court-stand">
                <div className="seat-ring"><span>{getInitial(nameOf(defId))}</span></div>
                <strong style={{ fontSize: 13 }}>{nameOf(defId)}</strong>
                {defItem ? (
                  <div className="comic-speech-bubble bubble-pop" style={{ marginTop: 4 }}>
                    «{defItem.subtitle}»
                  </div>
                ) : (
                  <span style={{ fontSize: 11, color: "var(--muted)" }}>
                    {s.submittedPlayerIds.includes(defId) ? "دفاعیه ثبت شد ✓" : `متهم ${idx + 1}...`}
                  </span>
                )}
                {canVote && (
                  <button
                    type="button"
                    className="btn btn-primary"
                    style={{ padding: "8px 10px", fontSize: 12, marginTop: 6 }}
                    onClick={() => onQuickAction?.({ targetPlayerId: defId })}
                  >
                    ✅ تبرئه
                  </button>
                )}
              </div>
            );
          })}
        </div>
      </div>
    );
  }

  // ------------------------------------------------------------------
  // 12. PIRATE'S SPLIT — Rolling Ocean Waves + Gleaming Gold Bars!
  // ------------------------------------------------------------------
  if (s.gameKind === 12) {
    return (
      <div className="stage-board stage-pirate">
        <div className="pirate-waves" />
        <div style={{ display: "flex", justifyContent: "space-between", alignItems: "center", marginBottom: 8, position: "relative", zIndex: 1 }}>
          <strong style={{ color: "#fef08a", fontSize: 14 }}>{s.promptTitle}</strong>
          <span className="badge badge-wait">🪙 100 سکه</span>
        </div>

        <div style={{ display: "flex", flexDirection: "column", gap: 6, position: "relative", zIndex: 1 }}>
          {s.publicItems.map((it) => {
            const m = it.subtitle.match(/(\d+)/);
            const coins = m ? Number(m[1]) : 0;
            return (
              <div key={it.id} className="pirate-row">
                <div style={{ display: "flex", justifyContent: "space-between", fontSize: 12 }}>
                  <strong>{it.title}</strong>
                  <span style={{ color: "#fef08a", fontWeight: 900 }}>
                    {s.phaseCode === "PROPOSE" ? "..." : `${coins} 🪙`}
                  </span>
                </div>
                <div className="hud-progress" style={{ height: 8, marginTop: 4 }}>
                  <div
                    className="hud-progress-fill gold-striped"
                    style={{ width: `${Math.min(100, coins)}%` }}
                  />
                </div>
              </div>
            );
          })}
        </div>
      </div>
    );
  }

  // ------------------------------------------------------------------
  // 13. MYSTERY SWAP — Shimmering Gift Boxes + Active Turn Spotlight!
  // ------------------------------------------------------------------
  if (s.gameKind === 13) {
    const actorId = s.activeActorIds[0];
    const isMyTurn = privateState?.canActNow && !busy;
    const isReveal = s.phaseCode === "REVEAL" || s.isCompleted;

    return (
      <div className="stage-board stage-boxes">
        <div className="suitcase-grid">
          {s.publicItems.map((it) => {
            const isMe = it.id === playerId;
            const isActor = it.id === actorId && !isReveal;
            const canSwap = isMyTurn && !isMe;

            return (
              <button
                key={it.id}
                type="button"
                disabled={!canSwap}
                onClick={() => {
                  if (canSwap && onQuickAction) {
                    onQuickAction({ choice: "SWAP", targetPlayerId: it.id });
                  }
                }}
                className={`suitcase-card ${isMe ? "my-box" : ""} ${isActor ? "actor-box" : ""} ${canSwap ? "inspectable" : ""} ${isReveal ? "crate-open" : ""}`}
              >
                <span className="suitcase-icon">
                  {isReveal ? it.subtitle.split(" ")[0] : isMe ? "🔓" : "🎁"}
                </span>
                <strong style={{ fontSize: 12 }}>
                  {it.title} {isMe ? "(تو)" : ""}
                </strong>
                <span style={{ fontSize: 10, color: isMe ? "#fef08a" : "var(--muted)" }}>
                  {isReveal
                    ? it.subtitle
                    : isMe
                    ? privateState?.roleInGameLabel?.replace("صندوق فعلی تو: ", "") ?? "مخفی"
                    : canSwap
                    ? "🔄 تعویض 👆"
                    : isActor
                    ? "⚡ نوبت او"
                    : "مهروموم"}
                </span>
              </button>
            );
          })}
        </div>
        {isMyTurn && (
          <button
            type="button"
            className="btn btn-success"
            style={{ marginTop: 10 }}
            onClick={() => onQuickAction?.({ choice: "KEEP" })}
          >
            🔒 صندوق خودم رو نگه می‌دارم
          </button>
        )}
      </div>
    );
  }

  return null;
}
