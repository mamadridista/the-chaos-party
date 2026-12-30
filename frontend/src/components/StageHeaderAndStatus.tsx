interface StageHeaderProps {
    title: string;
    phaseLabel: string;
    instruction: string;
    roundLabel?: string;
    progressText?: string;
}

export function StageHeaderBanner({
    title,
    phaseLabel,
    instruction,
    roundLabel,
    progressText,
}: StageHeaderProps) {
    return (
        <div
      className= "card"
    style = {{
        padding: "12px 14px",
            marginBottom: 10,
                borderColor: "rgba(253, 224, 71, 0.25)",
      }
}
    >
    <div
        style={
    {
        display: "flex",
            justifyContent: "space-between",
                alignItems: "center",
                    gap: 8,
                        flexWrap: "wrap",
                            marginBottom: 6,
        }
}
      >
    <strong className="cartoon-heading" style = {{ fontSize: 16 }}>
    { title }
        </strong>
        < div style = {{ display: "flex", gap: 5, flexWrap: "wrap" }}>
        { roundLabel && <span className="badge badge-wait" > { roundLabel } </span>}
{ progressText && <span className="badge badge-cyan" > { progressText } </span> }
<span className="badge badge-epic" > { phaseLabel } </span>
    </div>
    </div>
    < div style = {{ fontSize: 13, color: "#f8fafc", lineHeight: 1.55 }}> { instruction } </div>
        </div>
  );
}

interface StatusStripProps {
    personalStatus?: string;
    groupStatus: string;
    waitingHint?: string;
}

export function PhaseStatusStrip({
    personalStatus,
    groupStatus,
    waitingHint,
}: StatusStripProps) {
    return (
        <div
      style= {{
        display: "flex",
            flexDirection: "column",
                gap: 6,
                    padding: "9px 12px",
                        borderRadius: 12,
                            background: "rgba(255, 255, 255, 0.04)",
                                border: "1px solid var(--border)",
                                    marginBottom: 10,
      }
}
    >
    <div
        style={
    {
        display: "flex",
            justifyContent: "space-between",
                alignItems: "center",
                    gap: 8,
                        fontSize: 12,
        }
}
      >
    <span style={ { color: "#fde68a", fontWeight: 700 } }> { groupStatus } </span>
{ personalStatus && <span className="badge badge-ready" > { personalStatus } </span> }
</div>
{
    waitingHint && (
        <div style={ { fontSize: 12, color: "var(--muted)", lineHeight: 1.5 } }> { waitingHint } </div>
      )
}
</div>
  );
}