import { useEffect, useState } from "react";
import AnimatedNumber from "./AnimatedNumber";
import { ConfettiBurst } from "./CartoonAvatars";
import { gameFx } from "./gameFx";
import { soundEngine } from "./GameSoundEngine";
import { whoWouldApi } from "../services/whoWouldApi";
import type { WhoWouldPublicStateDto } from "../types/miniGames";

interface Props {
    playerId: string;
    isHost: boolean;
    publicState: WhoWouldPublicStateDto;
    isMultiRound?: boolean;
    isFinalRound?: boolean;
    roundLabel?: string;
    onExitToLobby: () => void;
}

export default function WhoWouldView({
    playerId,
    isHost,
    publicState,
    isMultiRound,
    isFinalRound,
    roundLabel,
    onExitToLobby,
}: Props) {
    const [selectedTargetId, setSelectedTargetId] = useState<string | null>(null);
    const [error, setError] = useState<string | null>(null);
    const [busy, setBusy] = useState(false);

    useEffect(() => {
        setSelectedTargetId(null);
        setError(null);
        if (publicState.phase === 3) {
            gameFx.burstCenter("gold", 24);
        } else if (publicState.phase === 4) {
            gameFx.burstCenter("victory", 32);
        }
    }, [publicState.currentQuestionIndex, publicState.phase]);

    const playerName = (id: string) =>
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

    const hasVoted = publicState.votedPlayerIds.includes(playerId);

    const latestResult =
        publicState.questionResults.length > 0
            ? publicState.questionResults[publicState.questionResults.length - 1]
            : null;

    const totalVotes = latestResult
        ? Math.max(1, Object.values(latestResult.voteCounts).reduce((a, b) => a + b, 0))
        : 1;

    const sortedPlayers = [...publicState.players].sort((a, b) => {
        const cpDiff = (publicState.finalCp[b.playerId] ?? 0) - (publicState.finalCp[a.playerId] ?? 0);
        if (cpDiff !== 0) return cpDiff;
        return (publicState.totalWwp[b.playerId] ?? 0) - (publicState.totalWwp[a.playerId] ?? 0);
    });

    return (
        <div className= "app-shell screen-enter" >
        <ConfettiBurst active={ publicState.phase === 4 } />

            < div className = "mini-title-strip" >
                <strong className="cartoon-heading" style = {{ fontSize: 16 }
}>👉 کی بیشتر؟</strong>
    < div style = {{ display: "flex", gap: 5 }}>
    { roundLabel && <span className="badge badge-wait" > { roundLabel } </span>}
<span className="badge badge-cyan" >
    { publicState.currentQuestionIndex + 1 } / { publicState.totalQuestions }
    </span>
    </div>
    </div>

    < div className = "stage-board stage-spotlight" >
        <div className="spotlight-beam beam-left" />
            <div className="spotlight-beam beam-right" />
                <div style={ { fontSize: 16, fontWeight: 900, color: "#fef08a", lineHeight: 1.6, textAlign: "center", position: "relative", zIndex: 1 } }>
                { publicState.questionText }
                    </div>
                    </div>

{ error && <div className="error-box" > { error } </div> }

{
    publicState.phase === 1 && (
        isHost ? (
            <button
            className= "btn btn-primary btn-sheen"
            disabled = { busy }
    onClick = {() => runAction(() => whoWouldApi.startSelection(publicState.matchId, `${publicState.currentQuestionIndex}:${publicState.phase}`))
}
          >
    شروع انتخاب 🚀
</button>
        ) : (
    <div className= "card" style = {{ textAlign: "center", fontSize: 12, color: "var(--muted)" }}>
            ⏳ سؤال را بخوان! به‌زودی(یا با شروع میزبان) رأی‌گیری باز می‌شود...
</div>
        )
      )}

{
    publicState.phase === 2 && (
        <div className="card card-focus" >
            <div style={ { display: "flex", justifyContent: "space-between", marginBottom: 8, fontSize: 12 } }>
                <strong>به کی می‌خوره؟</strong>
                    < span className = "badge badge-wait" >
                        { publicState.votedPlayerIds.length } / { publicState.players.length }
                        </span>
                        </div>

                        < div className = "player-grid" style = {{ marginTop: 0 }
}>
{
    publicState.players.map((p) => {
        const active = selectedTargetId === p.playerId;
        return (
            <button
                  key= { p.playerId }
        className = {`btn ${active ? "btn-primary selected-ring" : "btn-dark"}`
    }
                  disabled = { busy }
                  onClick = {() =>
        runAction(async () => {
            await whoWouldApi.submitSelection(publicState.matchId, playerId, p.playerId);
            setSelectedTargetId(p.playerId);
        })
                  }
    >
{ p.displayName } { active ? "✓" : "" }
</button>
              );
            })}
</div>

{
    !isHost && hasVoted && (
        <div style={ { fontSize: 11, color: "var(--muted)", textAlign: "center", marginTop: 8 } }>
              ✓ رأی تو ثبت شد({ publicState.votedPlayerIds.length } از { publicState.players.length } نفر رأی داده‌اند)...
    </div>
          )
}

{
    isHost && (
        <button
              className="btn btn-success"
    disabled = { busy || publicState.votedPlayerIds.length === 0
}
onClick = {() => runAction(() => whoWouldApi.resolveQuestion(publicState.matchId, `${publicState.currentQuestionIndex}:${publicState.phase}`))}
            >
    روشن کردن نورافکن 🌟
</button>
          )}
</div>
      )}

{
    publicState.phase === 3 && latestResult && (
        <div className="card" >
            <div className="spotlight-winner-box" >
                <span className="crown-bounce" style = {{ fontSize: 30 }
}>🌟</span>
    < strong > { latestResult.spotlightWinnerIds.map(playerName).join("، ") } </strong>
    </div>

    < div style = {{ display: "flex", flexDirection: "column", gap: 6, marginBottom: 10 }}>
    {
        publicState.players.map((p, idx) => {
            const votes = latestResult.voteCounts[p.playerId] ?? 0;
            const isWinner = latestResult.spotlightWinnerIds.includes(p.playerId);
            const pct = Math.round((votes / totalVotes) * 100);
            return (
                <div key= { p.playerId } className = "pirate-row lb-row-stagger" style = {{ animationDelay: `${idx * 55}ms` }
        }>
        <div style={{ display: "flex", justifyContent: "space-between", fontSize: 12 }} >
        <strong>{ p.displayName } { isWinner ? "👑" : "" } </strong>
            < span style = {{ color: "#fef08a", fontWeight: 900 }}> { votes } رأی </span>
                </div>
                < div className = "hud-progress" style = {{ height: 7, marginTop: 4 }}>
                    <div
                      className={ `hud-progress-fill ${isWinner ? "gold-striped" : ""}` }
style = {{ width: `${pct}%` }}
                    />
    </div>
    </div>
              );
            })}
</div>

{
    isHost ? (
        <button
              className= "btn btn-primary"
              disabled = { busy }
    onClick = {() => runAction(() => whoWouldApi.next(publicState.matchId, `${publicState.currentQuestionIndex}:${publicState.phase}`))
}
            >
{ publicState.currentQuestionIndex < publicState.totalQuestions - 1 ? "سؤال بعدی ⏭" : "نتیجه نهایی 🏆" }
    </button>
          ) : (
    <div style= {{ fontSize: 11, color: "var(--muted)", textAlign: "center" }}>
              ⏳ منتظر رفتن به { publicState.currentQuestionIndex < publicState.totalQuestions - 1 ? "سؤال بعدی" : "نتیجه نهایی" }...
</div>
          )}
</div>
      )}

{
    publicState.phase === 4 && (
        <div className="card hero-card" style = {{ textAlign: "center" }
}>
    <h3 className="cartoon-heading" style = {{ marginTop: 0, fontSize: 20 }}>🏆 پایان کی بیشتر؟</h3>
        < div className = "score-strip" style = {{ justifyContent: "center", marginBottom: 12 }}>
        {
            sortedPlayers.map((p, idx) => (
                <span key= { p.playerId } className = "score-pill" >
                <span>#{ idx + 1} { p.displayName } </span>
                    < span style = {{ color: "#86efac" }}>
                        +<AnimatedNumber value={ publicState.finalCp[p.playerId] ?? 0 } />
                            </span>
                            </span>
            ))}
</div>
    < button className = "btn btn-secondary btn-sheen" onClick = { onExitToLobby } >
    { isFinalRound? "🎭 مراسم افشای بزرگ": isMultiRound ? "جدول امتیازات 📊" : "صفحه اصلی" }
        </button>
        </div>
      )}
</div>
  );
}