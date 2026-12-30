import { useEffect, useState } from "react";
import AnimatedNumber from "./AnimatedNumber";
import ArcadeStageVisuals from "./ArcadeStageVisuals";
import { ConfettiBurst } from "./CartoonAvatars";
import { soundEngine } from "./GameSoundEngine";
import { InlineMatchChat } from "./MatchChatBox";
import { arcadeApi } from "../services/arcadeApi";
import type {
  ArcadePrivateStateDto,
  ArcadePublicStateDto,
  ChatMessageDto,
} from "../types/arcade";

interface Props {
  playerId: string;
  isHost: boolean;
  publicState: ArcadePublicStateDto;
  privateState: ArcadePrivateStateDto | null;
  chatMessages: ChatMessageDto[];
  isChatAllowed: boolean;
  chatChannel: string;
  chatLabelFa: string | null;
  isMultiRound?: boolean;
  isFinalRound?: boolean;
  roundLabel?: string;
  twistLabel?: string;
  onExitToLobby: () => void;
}

export default function PartyArcadeView({
  playerId,
  isHost,
  publicState,
  privateState,
  chatMessages,
  isChatAllowed,
  chatChannel,
  chatLabelFa,
  isMultiRound,
  isFinalRound,
  roundLabel,
  twistLabel,
  onExitToLobby,
}: Props) {
  const s = publicState.state;
  const p = privateState?.state ?? null;

  const [textInput, setTextInput] = useState("");
  const [bidAmount, setBidAmount] = useState(25);
  const [selectedTarget, setSelectedTarget] = useState<string>("");
  const [splitMap, setSplitMap] = useState<Record<string, number>>({});
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);

  function buildEqualSplit(): Record<string, number> {
    const count = Math.max(1, publicState.players.length);
    const equal = Math.floor(100 / count);
    let rem = 100 - equal * count;
    const initial: Record<string, number> = {};
    for (const pl of publicState.players) {
      initial[pl.playerId] = equal + (rem > 0 ? 1 : 0);
      if (rem > 0) rem--;
    }
    return initial;
  }

  useEffect(() => {
    setTextInput("");
    setSelectedTarget("");
    setError(null);
    if (p?.numericBudget !== null && p?.numericBudget !== undefined) {
      setBidAmount(Math.min(25, p.numericBudget));
    }
    if (p?.inputMode === "SPLIT_100" && publicState.players.length > 0) {
      const count = Math.max(1, publicState.players.length);
      const equal = Math.floor(100 / count);
      let rem = 100 - equal * count;
      const initial: Record<string, number> = {};
      for (const pl of publicState.players) {
        initial[pl.playerId] = equal + (rem > 0 ? 1 : 0);
        if (rem > 0) rem--;
      }
      setSplitMap(initial);
    }
    if (s.phaseCode === "BOOM") {
      soundEngine.playBoom();
    }
  }, [s.phaseCode, s.subRound, s.gameKind, p?.inputMode, p?.numericBudget, publicState.players]);

  async function sendAction(payload: {
    choice?: string;
    targetPlayerId?: string;
    text?: string;
    amount?: number;
    splitMap?: Record<string, number>;
  }) {
    soundEngine.playCoin();
    setError(null);
    setBusy(true);
    try {
      await arcadeApi.submitAction(publicState.matchId, {
        playerId,
        actionType: "SUBMIT",
        ...payload,
      });
    } catch (err) {
      setError(err instanceof Error ? err.message : "خطا");
    } finally {
      setBusy(false);
    }
  }

  async function handleHostAdvance() {
    soundEngine.playReady();
    setError(null);
    setBusy(true);
    try {
      await arcadeApi.advance(publicState.matchId, `${s.subRound}:${s.phaseCode}`);
    } catch (err) {
      setError(err instanceof Error ? err.message : "خطا");
    } finally {
      setBusy(false);
    }
  }

  const splitSum = Object.values(splitMap).reduce((a, b) => a + b, 0);

  function adjustSplit(pid: string, delta: number) {
    soundEngine.playClick();
    setSplitMap((prev) => ({
      ...prev,
      [pid]: Math.max(0, Math.min(100, (prev[pid] ?? 0) + delta)),
    }));
  }

  function applyGreedyPreset() {
    soundEngine.playClick();
    const next: Record<string, number> = {};
    const allies = publicState.players.filter((pl) => pl.playerId !== playerId);
    const neededAllies = Math.max(1, Math.floor(allies.length / 2));
    const bribe = Math.floor(40 / neededAllies);
    let myGold = 100;
    allies.forEach((a, idx) => {
      if (idx < neededAllies) {
        next[a.playerId] = bribe;
        myGold -= bribe;
      } else {
        next[a.playerId] = 0;
      }
    });
    next[playerId] = myGold;
    setSplitMap(next);
  }

  const sortedPlayers = [...publicState.players].sort(
    (a, b) => (s.scores[b.playerId] ?? 0) - (s.scores[a.playerId] ?? 0)
  );

  const btnStyleClass = (style: string | null) => {
    if (style === "success") return "btn-success";
    if (style === "danger") return "btn-danger";
    if (style === "secondary") return "btn-secondary";
    if (style === "primary") return "btn-primary";
    return "btn-dark";
  };

  const controlsHandledInStage =
    s.gameKind === 5 ||
    s.gameKind === 8 ||
    s.gameKind === 13 ||
    (s.gameKind === 9 && p?.inputMode === "TARGET");

  const showInlineChat = !s.isCompleted && isChatAllowed && (chatChannel === "table" || chatChannel === "room");

  return (
    <div className="app-shell screen-enter">
      <ConfettiBurst active={s.isCompleted} />

      {error && <div className="error-box">{error}</div>}

      <div className="mini-title-strip">
        <strong className="cartoon-heading" style={{ fontSize: 16 }}>{s.gameTitleFa.split("(")[0].trim()}</strong>
        <div style={{ display: "flex", gap: 5 }}>
          {roundLabel && <span className="badge badge-wait">{roundLabel}</span>}
          <span className="badge badge-cyan">{s.subRound}/{s.totalSubRounds}</span>
        </div>
      </div>

      {twistLabel && twistLabel !== "عادی" && (
        <div className="twist-banner">{twistLabel}</div>
      )}

      {/* Bespoke Animated Stage */}
      <ArcadeStageVisuals
        playerId={playerId}
        publicState={publicState}
        privateState={p}
        selectedTarget={selectedTarget}
        onSelectTarget={(tid) => {
          soundEngine.playClick();
          setSelectedTarget(tid);
        }}
        onQuickAction={(payload) => sendAction(payload)}
        busy={busy}
      />

      {s.highlights.length > 0 && (
        <div className="highlight-strip">
          {s.highlights.slice(0, 2).map((h, i) => (
            <div key={i} className="highlight-pill">{h}</div>
          ))}
        </div>
      )}

      {/* Focused Action Controls */}
      {p && !s.isCompleted && !controlsHandledInStage && (p.canActNow || p.currentSubmissionLabel) && (
        <div className={`card ${p.canActNow ? "card-focus" : ""}`} style={{ padding: 12 }}>
          {p.currentSubmissionLabel && (
            <div style={{ textAlign: "center", marginBottom: p.canActNow ? 8 : 0 }}>
              <span className="badge badge-ready">✓ {p.currentSubmissionLabel}</span>
            </div>
          )}

          {p.canActNow && (
            <div style={{ display: "flex", flexDirection: "column", gap: 8 }}>
              {p.inputMode === "CHOICE" && (
                <div className={p.choices.length === 2 ? "dual-action-grid" : "stack-action"}>
                  {p.choices.map((opt) => (
                    <button
                      key={opt.code}
                      className={`btn btn-tall ${btnStyleClass(opt.style)}`}
                      disabled={busy}
                      onClick={() => sendAction({ choice: opt.code })}
                    >
                      {opt.label.split("(")[0].trim()}
                    </button>
                  ))}
                </div>
              )}

              {p.inputMode === "CHOICE_AND_TEXT" && (
                <>
                  <input
                    className="input"
                    style={{ marginBottom: 0 }}
                    value={textInput}
                    onChange={(e) => setTextInput(e.target.value)}
                    placeholder="جمله بلوف کوتاه (اختیاری)..."
                  />
                  <div className="dual-action-grid">
                    {p.choices.map((opt) => (
                      <button
                        key={opt.code}
                        className={`btn btn-tall ${btnStyleClass(opt.style)}`}
                        disabled={busy}
                        onClick={() => sendAction({ choice: opt.code, text: textInput })}
                      >
                        {opt.code === "GIVE_DIAMOND" ? "💎 جام الماس بده" : "☠️ جام زهر بده"}
                      </button>
                    ))}
                  </div>
                </>
              )}

              {p.inputMode === "TEXT" && (
                <form
                  style={{ display: "flex", gap: 6 }}
                  onSubmit={(e) => {
                    e.preventDefault();
                    if (textInput.trim().length >= 2) sendAction({ text: textInput });
                  }}
                >
                  <input
                    className="input"
                    style={{ marginBottom: 0, flex: 1 }}
                    value={textInput}
                    onChange={(e) => setTextInput(e.target.value)}
                    placeholder="دفاعیه یک‌خطی..."
                  />
                  <button
                    type="submit"
                    className="btn btn-primary"
                    style={{ width: "auto", padding: "0 16px" }}
                    disabled={busy || textInput.trim().length < 2}
                  >
                    ارسال
                  </button>
                </form>
              )}

              {p.inputMode === "TARGET_MULTI_OR_PASS" &&
                p.choices.map((opt) => (
                  <button
                    key={opt.code}
                    className="btn btn-success"
                    disabled={busy}
                    onClick={() => sendAction({ choice: opt.code })}
                  >
                    ✅ باز کردن چمدان‌ها
                  </button>
                ))}

              {p.inputMode === "CHOICE_WITH_OPTIONAL_TARGET" && (
                <div className="triple-action-grid">
                  <button
                    className="btn btn-secondary"
                    disabled={busy}
                    onClick={() => sendAction({ choice: "LOOT" })}
                  >
                    💰 غارت
                  </button>
                  <button
                    className="btn btn-success"
                    disabled={busy}
                    onClick={() => sendAction({ choice: "SHIELD" })}
                  >
                    🛡️ سپر
                  </button>
                  <button
                    className="btn btn-danger"
                    disabled={busy || !selectedTarget}
                    onClick={() => sendAction({ choice: "SHOOT", targetPlayerId: selectedTarget })}
                  >
                    🎯 شلیک
                  </button>
                </div>
              )}

              {p.inputMode === "BID" && (
                <>
                  <div style={{ display: "flex", justifyContent: "space-between", alignItems: "center" }}>
                    <span className="badge badge-wait" style={{ fontSize: 13 }}>
                      🪙 {bidAmount}/{p.numericBudget ?? 100}
                    </span>
                    <div style={{ display: "flex", gap: 4 }}>
                      {[0, 15, 35, p.numericBudget ?? 100].map((v, i) => (
                        <button
                          key={i}
                          type="button"
                          className="taunt-chip"
                          onClick={() => {
                            soundEngine.playClick();
                            setBidAmount(Math.min(v, p.numericBudget ?? 100));
                          }}
                        >
                          {i === 3 ? "همه!" : v}
                        </button>
                      ))}
                    </div>
                  </div>
                  <input
                    type="range"
                    min={p.numericMin ?? 0}
                    max={p.numericMax ?? 100}
                    step={5}
                    value={bidAmount}
                    onChange={(e) => setBidAmount(Number(e.target.value))}
                    style={{ width: "100%" }}
                  />
                  <button
                    className="btn btn-primary"
                    disabled={busy}
                    onClick={() => sendAction({ amount: bidAmount })}
                  >
                    🔨 ثبت {bidAmount} ژتون
                  </button>
                </>
              )}

              {p.inputMode === "SPLIT_100" && (
                <>
                  <div style={{ display: "flex", justifyContent: "space-between", alignItems: "center" }}>
                    <span className={`badge ${splitSum === 100 ? "badge-ready" : "badge-wait"}`}>
                      🪙 {splitSum}/100
                    </span>
                    <div style={{ display: "flex", gap: 5 }}>
                      <button type="button" className="taunt-chip" onClick={() => setSplitMap(buildEqualSplit())}>
                        ⚖️ مساوی
                      </button>
                      <button type="button" className="taunt-chip" onClick={applyGreedyPreset}>
                        😈 طمع
                      </button>
                    </div>
                  </div>
                  {publicState.players.map((pl) => (
                    <div
                      key={pl.playerId}
                      className="player-tile"
                      style={{ flexDirection: "row", justifyContent: "space-between", alignItems: "center", padding: "6px 10px" }}
                    >
                      <strong style={{ fontSize: 12 }}>{pl.displayName}</strong>
                      <div style={{ display: "flex", alignItems: "center", gap: 3 }}>
                        <button type="button" className="taunt-chip" onClick={() => adjustSplit(pl.playerId, -10)}>-10</button>
                        <button type="button" className="taunt-chip" onClick={() => adjustSplit(pl.playerId, -1)}>-1</button>
                        <span className="badge badge-wait" style={{ minWidth: 34, justifyContent: "center" }}>
                          {splitMap[pl.playerId] ?? 0}
                        </span>
                        <button type="button" className="taunt-chip" onClick={() => adjustSplit(pl.playerId, 1)}>+1</button>
                        <button type="button" className="taunt-chip" onClick={() => adjustSplit(pl.playerId, 10)}>+10</button>
                      </div>
                    </div>
                  ))}
                  <button
                    className="btn btn-success"
                    disabled={busy || splitSum !== 100}
                    onClick={() => sendAction({ splitMap })}
                  >
                    ⚓ ارسال تقسیم ({splitSum}/100)
                  </button>
                </>
              )}
            </div>
          )}
        </div>
      )}

      {/* Authoritative Phase-Aware Inline Chat */}
      {showInlineChat && (
        <InlineMatchChat
          matchId={publicState.matchId}
          playerId={playerId}
          messages={chatMessages}
          channel={chatChannel === "table" ? "table" : "room"}
          isAllowed={isChatAllowed}
          title={chatLabelFa ?? undefined}
        />
      )}

      {/* Compact Live Score Strip + Advance */}
      <div className="card" style={{ padding: 10 }}>
        <div className="score-strip" style={{ marginBottom: (isHost && s.canHostAdvance && !s.isCompleted) || s.isCompleted ? 8 : 0 }}>
          {sortedPlayers.map((pl, idx) => (
            <span key={pl.playerId} className="score-pill">
              <span style={{ color: "var(--muted)" }}>#{idx + 1}</span>
              <span>{pl.displayName}</span>
              <span style={{ color: "#86efac" }}><AnimatedNumber value={s.scores[pl.playerId] ?? 0} /></span>
            </span>
          ))}
        </div>

        {!s.isCompleted && isHost && s.canHostAdvance && (
          <button className="btn btn-success" disabled={busy} onClick={handleHostAdvance}>
            {s.hostAdvanceLabelFa ?? "مرحله بعد"}
          </button>
        )}

        {s.isCompleted && (
          <button className="btn btn-secondary" onClick={onExitToLobby}>
            {isFinalRound ? "🎭 مراسم افشای بزرگ" : isMultiRound ? "جدول امتیازات 📊" : "صفحه اصلی"}
          </button>
        )}
      </div>
    </div>
  );
}
