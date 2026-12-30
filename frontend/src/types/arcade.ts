import type { MatchPlayerInfoDto } from "./findTheSpy";
import type { ActiveMiniGameType } from "./room";

export type PermanentCharacterRole = 1 | 2 | 3 | 4 | 5 | 6 | 7 | 8 | 9 | 10;
export type PermanentMissionType = 1 | 2 | 3 | 4 | 5 | 6 | 7 | 8;
export type ShowTwistType = 0 | 1 | 2 | 3;
export type GrandRevealPhase = 0 | 1 | 2;

export interface ArcadeChoiceOption {
  code: string;
  label: string;
  description: string | null;
  style: string | null;
}

export interface ArcadePairInfo {
  groupLabel: string;
  memberIds: string[];
  detail: string | null;
}

export interface ArcadePublicItem {
  id: string;
  title: string;
  subtitle: string;
  badge: string | null;
  highlighted: boolean;
}

export interface ArcadePublicSnapshot {
  gameKind: ActiveMiniGameType;
  gameTitleFa: string;
  gameSubtitleFa: string;
  phaseCode: string;
  phaseLabelFa: string;
  subRound: number;
  totalSubRounds: number;
  isCompleted: boolean;
  canHostAdvance: boolean;
  hostAdvanceLabelFa: string | null;
  promptTitle: string;
  promptBody: string;
  meterValue: number | null;
  meterMax: number | null;
  meterLabel: string | null;
  activeActorIds: string[];
  submittedPlayerIds: string[];
  publicChoices: ArcadeChoiceOption[];
  pairs: ArcadePairInfo[];
  publicItems: ArcadePublicItem[];
  highlights: string[];
  scores: Record<string, number>;
}

export interface ArcadePrivateSnapshot {
  playerId: string;
  roleInGameLabel: string | null;
  secretTitle: string | null;
  secretDetail: string | null;
  canActNow: boolean;
  actionPromptFa: string | null;
  inputMode: string | null;
  numericMin: number | null;
  numericMax: number | null;
  numericBudget: number | null;
  choices: ArcadeChoiceOption[];
  validTargetPlayerIds: string[];
  currentSubmissionLabel: string | null;
}

export interface ArcadePublicStateDto {
  matchId: string;
  roomCode: string;
  players: MatchPlayerInfoDto[];
  state: ArcadePublicSnapshot;
}

export interface ArcadePrivateStateDto {
  matchId: string;
  playerId: string;
  state: ArcadePrivateSnapshot;
}

export interface PermanentRolePrivateDto {
  matchId: string;
  playerId: string;
  role: PermanentCharacterRole;
  characterKey: string;
  characterNameFa: string;
  roleTitleFa: string;
  powerCode: string;
  powerNameFa: string;
  powerDescriptionFa: string;
  passiveNameFa: string;
  passiveDescriptionFa: string;
  usesRemaining: number;
  maxUses: number;
  canUseThisRound: boolean;
  requiresTarget: boolean;
  canTargetSelf: boolean;
  missionType: PermanentMissionType;
  missionTitleFa: string;
  missionDescriptionFa: string;
  missionRewardCp: number;
  nextMiniGamePreviewFa: string | null;
  isPartyFeverActive: boolean;
  privateIntel: string[];
  knownRoles: Record<string, PermanentCharacterRole>;
}

export interface GrandRevealPlayerResultDto {
  playerId: string;
  displayName: string;
  role: PermanentCharacterRole;
  characterKey: string;
  characterNameFa: string;
  roleTitleFa: string;
  missionTitleFa: string;
  missionDescriptionFa: string;
  missionSucceeded: boolean;
  missionBonusCp: number;
  missionNote: string;
  correctRoleGuesses: number;
  roleGuessBonusCp: number;
  extraRoleBonusCp: number;
  finalTotalCp: number;
  finalRank: number;
}

export interface GrandRevealStateDto {
  matchId: string;
  roomCode: string;
  phase: GrandRevealPhase;
  submittedGuessPlayerIds: string[];
  results: GrandRevealPlayerResultDto[];
}

export interface LiveTauntDto {
  matchId: string;
  roomCode: string;
  playerId: string;
  displayName: string;
  characterKey: string;
  message: string;
  sentAtUtc: string;
}

export interface ChatMessageDto {
  messageId: string;
  matchId: string;
  roomCode: string;
  channel: "room" | "table" | string;
  senderId: string;
  senderName: string;
  text: string;
  sentAtUtc: string;
}
