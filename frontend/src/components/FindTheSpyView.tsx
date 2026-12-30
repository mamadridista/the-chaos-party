import { useEffect, useState } from "react";
import AnimatedNumber from "./AnimatedNumber";
import { ConfettiBurst } from "./CartoonAvatars";
import { StageHeaderBanner } from "./StageHeaderAndStatus";
import { gameFx } from "./gameFx";
import { soundEngine } from "./GameSoundEngine";
import { InlineMatchChat } from "./MatchChatBox";
import { findTheSpyApi } from "../services/findTheSpyApi";
import type { ChatMessageDto } from "../types/arcade";
import type {
  FindTheSpyPrivateInfoDto,
  FindTheSpyPublicStateDto,
} from "../types/findTheSpy";

interface Props {
  playerId: string;
  isHost: boolean;
  publicState: FindTheSpyPublicStateDto;
  privateInfo: FindTheSpyPrivateInfoDto | null;
  chatMessages: ChatMessageDto[];
  isChatAllowed: boolean;
  onExitToLobby: () => void;
  isMultiRound?: boolean;
  isFinalRound?: boolean;
  roundLabel?: string;
}

export default function FindTheSpyView({
  playerId,
  isHost,
  publicState,
  privateInfo,
  chatMessages,
  isChatAllowed,
  isMultiRound,
  isFinalRound,
  roundLabel,
  onExitToLobby,
}: Props) {
  const [clueText, setClueText] = useState("");
  const [spyGuess, setSpyGuess] = useState("");
  const [selectedVote, setSelectedVote] = useState<string | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);

  useEffect(() => {
    setSelectedVote(null);
    setError(null);
    if (publicState.phase === 6) {
      gameFx.burstCenter("danger", 26);
      gameFx.flash("rgba(239, 68, 68, 0.25)");
      gameFx.shake("soft");
    } else if (publicState.phase === 7) {
      gameFx.burstCenter("victory", 34);
      gameFx.flash("rgba(250, 204, 21, 0.24)");
    }
  }, [publicState.phase]);

  const playerName = (id: string | null) =>
    publicState.players.find((p) => p.playerId === id)?.displayName ?? "نامشخص";

  async function runAction(fn: () => Promise<unknown>) {
    soundEngine.playCoin();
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

  const isMyTurn = publicState.currentTurnPlayerId === playerId;
  const isSpy = privateInfo?.isSpy ?? false;
  const isDiscussionOrVote =
    publicState.phase === 3 || publicState.phase === 4 || publicState.phase === 5;

  const votablePlayers =
    publicState.phase === 5
      ? publicState.players.filter(
          (p) => publicState.runoffCandidates.includes(p.playerId) && p.playerId !== playerId
        )
      : publicState.players.filter((p) => p.playerId !== playerId);

  return (
    <div className="app-shell screen-enter">
      <ConfettiBurst active={publicState.phase === 7} />
        < StageHeaderBanner
    title = "🕵️ جاسوس کیه؟"
    roundLabel = { roundLabel }
    progressText={roundLabel}
phaseLabel = {
    publicState.phase === 1
        ? "معرفی نقش"
        : publicState.phase === 2
            ? "نوبت سرنخ"
            : publicState.phase === 3
                ? "بحث و رأی"
                : publicState.phase === 4
                    ? "رأی‌گیری نهایی"
                    : publicState.phase === 5
                        ? "رأی مجدد"
                        : publicState.phase === 6
                            ? "حدس جاسوس"
                            : "نتیجه راند"
}
instruction = {
    publicState.phase === 1
        ? "نقش مخفی خود را بررسی کن و آماده شروع شو."
        : publicState.phase === 2
            ? "یک سرنخ کوتاه و هوشمندانه بده تا هم‌تیمی‌ها بشناسندت و جاسوس لو برود."
            : publicState.phase === 3 || publicState.phase === 4 || publicState.phase === 5
                ? "سرنخ‌ها را مقایسه کن و به مشکوک‌ترین نفر رأی بده."
                : publicState.phase === 6
                    ? "جاسوس در تلاش است کلمه مخفی را حدس بزند."
                    : "نتیجه این راند و امتیازها مشخص شد."
}
    />
      <div className="mini-title-strip">
        <strong className="cartoon-heading" style={{ fontSize: 16 }}>🕵️ جاسوس کیه؟</strong>
        <div style={{ display: "flex", gap: 5 }}>
          {roundLabel && <span className="badge badge-wait">{roundLabel}</span>}
          <span className="badge badge-cyan">{publicState.category}</span>
        </div>
      </div>

      {/* Animated Radar & Classified Dossier Stage */}
      <div className={`stage-board stage-spy ${privateInfo?.isSpy ? "spy-mode" : "citizen-mode"}`}>
        <div className="spy-radar-ring" />
        <div className="spy-radar-sweep" />
        {privateInfo && (
          <div className="spy-dossier">
            <span className="spy-stamp stamp-slam">
              {privateInfo.isSpy ? "TOP SECRET • SPY" : "VERIFIED • CITIZEN"}
            </span>
            <div className="spy-word-big">
              {privateInfo.isSpy ? "🕵️ تو جاسوس هستی!" : `🔑 ${privateInfo.secretWord}`}
            </div>
          </div>
        )}

        {publicState.phase === 2 && (
          <div className="vault-crew-row" style={{ marginTop: 10, position: "relative", zIndex: 1 }}>
            {publicState.players.map((pl) => {
              const active = pl.playerId === publicState.currentTurnPlayerId;
              return (
                <span key={pl.playerId} className={`crew-chip ${active ? "inside active-turn-pill" : "escaped"}`}>
                  {active ? "⚡ " : ""}{pl.displayName}
                </span>
              );
            })}
          </div>
        )}
      </div>

      {error && <div className="error-box">{error}</div>}

      {publicState.phase === 1 && (
        <div className="card" style={{ textAlign: "center" }}>
          <div style={{ fontSize: 12, color: "var(--muted)", marginBottom: isHost ? 10 : 0 }}>
            نقشت رو حفظ کن
          </div>
          {isHost && (
            <button
              className="btn btn-primary btn-sheen"
              disabled={busy}
              onClick={() => runAction(() => findTheSpyApi.startClues(publicState.matchId, String(publicState.phase)))}
            >
              شروع سرنخ‌دهی (۳ دور) 🚀
            </button>
          )}
        </div>
      )}

      {publicState.phase === 2 && (
        <div className={`card ${isMyTurn ? "card-focus" : ""}`}>
          <div style={{ display: "flex", justifyContent: "space-between", alignItems: "center", marginBottom: 8 }}>
            <span className="badge badge-epic">دور {publicState.currentClueRound}/3</span>
            <span className={`badge ${isMyTurn ? "badge-ready" : "badge-wait"}`}>
              {isMyTurn ? "⚡ نوبت تو!" : playerName(publicState.currentTurnPlayerId)}
            </span>
          </div>

          {isMyTurn ? (
            <form
              style={{ display: "flex", gap: 6 }}
              onSubmit={(e) => {
                e.preventDefault();
                if (clueText.trim().length < 2 || busy) return;
                runAction(async () => {
                  await findTheSpyApi.submitClue(publicState.matchId, playerId, clueText);
                  setClueText("");
                });
              }}
            >
              <input
                className="input"
                style={{ marginBottom: 0, flex: 1 }}
                value={clueText}
                onChange={(e) => setClueText(e.target.value)}
                placeholder="سرنخ کوتاه..."
              />
              <button
                type="submit"
                className="btn btn-primary"
                style={{ width: "auto", padding: "0 16px" }}
                disabled={busy || clueText.trim().length < 2}
              >
                ثبت
              </button>
            </form>
          ) : (
            <div style={{ color: "var(--muted)", textAlign: "center", fontSize: 12 }}>
              در انتظار سرنخ...
            </div>
          )}
        </div>
      )}

      {isDiscussionOrVote && (
        <>
          <InlineMatchChat
            matchId={publicState.matchId}
            playerId={playerId}
            messages={chatMessages}
            channel="room"
            isAllowed={isChatAllowed}
            title="💬 چت بحث و بازجویی"
            quickChips={["سرنخش مشکوک بود 👀", "من شهروندم 😇", "جاسوس لو رفت 🎯", "بلوف می‌زنه 😏"]}
          />

          <div className="card card-focus" style={{ padding: 12 }}>
            <div style={{ fontWeight: 900, fontSize: 13, marginBottom: 8 }}>
              {publicState.phase === 5 ? "⚖️ رأی‌گیری دور دوم (Runoff)" : "🗳️ انتخاب متهم"}
            </div>

            <div className="player-grid" style={{ marginTop: 0 }}>
              {votablePlayers.map((p) => {
                const active = selectedVote === p.playerId;
                return (
                  <button
                    key={p.playerId}
                    className={`btn ${active ? "btn-danger selected-ring" : "btn-dark"}`}
                    disabled={busy}
                    onClick={() =>
                      runAction(async () => {
                        await findTheSpyApi.castVote(publicState.matchId, playerId, p.playerId);
                        setSelectedVote(p.playerId);
                      })
                    }
                  >
                    {p.displayName} {active ? "🎯" : ""}
                  </button>
                );
              })}
            </div>

            {isHost && publicState.phase === 3 && (
              <button
                className="btn btn-success"
                disabled={busy}
                onClick={() => runAction(() => findTheSpyApi.prepareVote(publicState.matchId, String(publicState.phase)))}
              >
                شمارش آرا ⚖️
              </button>
            )}

            {isHost && (publicState.phase === 4 || publicState.phase === 5) && (
              <button
                className="btn btn-success"
                disabled={busy}
                onClick={() => runAction(() => findTheSpyApi.resolveVote(publicState.matchId, String(publicState.phase)))}
              >
                اعلام متهم 🎯
              </button>
            )}
          </div>
        </>
      )}

      {publicState.phase === 6 && (
        <div className="card card-focus" style={{ textAlign: "center" }}>
          <strong style={{ color: "#fca5a5", fontSize: 15 }}>
            🎯 متهم: {playerName(publicState.accusedPlayerId)}
          </strong>
          {isSpy ? (
            <form
              style={{ display: "flex", gap: 6, marginTop: 10 }}
              onSubmit={(e) => {
                e.preventDefault();
                if (!spyGuess.trim() || busy) return;
                runAction(() => findTheSpyApi.submitSpyGuess(publicState.matchId, playerId, spyGuess));
              }}
            >
              <input
                className="input"
                style={{ marginBottom: 0, flex: 1 }}
                value={spyGuess}
                onChange={(e) => setSpyGuess(e.target.value)}
                placeholder="حدس کلمه مخفی..."
              />
              <button
                type="submit"
                className="btn btn-danger"
                style={{ width: "auto", padding: "0 16px" }}
                disabled={busy || !spyGuess.trim()}
              >
                حدس
              </button>
            </form>
          ) : (
            <div style={{ color: "var(--muted)", fontSize: 12, marginTop: 6 }}>
              در انتظار حدس جاسوس...
            </div>
          )}
        </div>
      )}

      {publicState.phase === 7 && (
        <div className="card hero-card" style={{ textAlign: "center" }}>
          <h3 className="cartoon-heading" style={{ margin: "0 0 6px", fontSize: 20 }}>
            {publicState.outcome === 1 ? "🎉 برد شهروندها!" : "🕵️ برد جاسوس!"}
          </h3>
          <div style={{ fontSize: 13, marginBottom: 10 }}>
            🕵️ <strong>{playerName(publicState.revealedSpyPlayerId)}</strong> • 🔑{" "}
            <strong style={{ color: "#86efac" }}>{publicState.revealedSecretWord}</strong>
          </div>

          <div className="score-strip" style={{ justifyContent: "center", marginBottom: 12 }}>
            {publicState.players.map((p) => (
              <span key={p.playerId} className="score-pill">
                <span>{p.displayName}</span>
                <span style={{ color: "#86efac" }}>
                  +<AnimatedNumber value={publicState.cpRewards[p.playerId] ?? 0} />
                </span>
              </span>
            ))}
          </div>

          <button className="btn btn-secondary btn-sheen" onClick={onExitToLobby}>
            {isFinalRound ? "🎭 مراسم افشای بزرگ" : isMultiRound ? "جدول امتیازات 📊" : "صفحه اصلی"}
          </button>
        </div>
      )}

      {publicState.clues.length > 0 && (
        <div className="card" style={{ padding: 10 }}>
          <div className="score-strip">
            {publicState.clues.map((c, idx) => (
              <span key={`${c.clueRound}-${c.playerId}-${idx}`} className="score-pill">
                <span style={{ color: "var(--muted)" }}>{playerName(c.playerId)}:</span>
                <strong>{c.isNoResponse ? "—" : c.text}</strong>
              </span>
            ))}
          </div>
        </div>
      )}
    </div>
  );
}
