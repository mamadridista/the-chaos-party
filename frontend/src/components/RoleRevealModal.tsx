import { useEffect } from "react";
import { CartoonAvatar } from "./CartoonAvatars";
import { gameFx } from "./gameFx";
import { soundEngine } from "./GameSoundEngine";
import type { PermanentRolePrivateDto } from "../types/arcade";

interface Props {
  role: PermanentRolePrivateDto | null;
  open: boolean;
  onClose: () => void;
}

export default function RoleRevealModal({ role, open, onClose }: Props) {
  useEffect(() => {
    if (open && role) {
      gameFx.burstCenter("epic", 28);
      gameFx.flash("rgba(250, 204, 21, 0.2)");
    }
  }, [open, role]);

  if (!open || !role) return null;

  return (
    <div className="cinematic-backdrop" onClick={onClose}>
      <div
        className="cinematic-stage role-reveal-card-slam"
        style={{ padding: 20, maxWidth: 420, textAlign: "center" }}
        onClick={(e) => e.stopPropagation()}
      >
        <div className="modal-sunburst" />
        <div style={{ position: "relative", zIndex: 1 }}>
          <span className="badge badge-wait">🔒 شخصیت مخفی تو</span>

          <div className="role-avatar-pedestal">
            <CartoonAvatar characterId={role.characterKey} size={126} mood="victory" animated />
          </div>

          <h2 className="cartoon-heading" style={{ margin: "0 0 6px", fontSize: 22 }}>
            {role.characterNameFa}
          </h2>
          <span className="badge badge-epic">{role.roleTitleFa} • {role.maxUses} بار</span>

          <div className="player-tile" style={{ marginTop: 12, textAlign: "right" }}>
            <div style={{ fontSize: 12 }}>
              <strong>⚡ {role.powerNameFa}:</strong> {role.powerDescriptionFa}
            </div>
            <div style={{ fontSize: 11, color: "var(--muted)", marginTop: 4 }}>
              <strong>✨ {role.passiveNameFa}:</strong> {role.passiveDescriptionFa}
            </div>
          </div>

          <div className="mission-box" style={{ marginTop: 10, marginBottom: 14, textAlign: "right" }}>
            <div style={{ display: "flex", justifyContent: "space-between", alignItems: "center" }}>
              <strong style={{ color: "#7dd3fc", fontSize: 13 }}>🎯 {role.missionTitleFa}</strong>
              <span className="badge badge-ready">+{role.missionRewardCp} CP</span>
            </div>
            <div style={{ fontSize: 12, marginTop: 4 }}>{role.missionDescriptionFa}</div>
          </div>

          <button
            className="btn btn-success"
            onClick={() => {
              soundEngine.playReady();
              onClose();
            }}
          >
            بزن بریم! 🚀
          </button>
        </div>
      </div>
    </div>
  );
}
