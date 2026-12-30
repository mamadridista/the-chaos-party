import type {
  ArcadePrivateStateDto,
  ArcadePublicStateDto,
  ChatMessageDto,
  GrandRevealPhase,
  GrandRevealStateDto,
  PermanentRolePrivateDto,
  ShowTwistType,
} from "./arcade";
import type { FindTheSpyPrivateInfoDto, FindTheSpyPublicStateDto } from "./findTheSpy";
import type { FakeItPublicStateDto, WhoWouldPublicStateDto } from "./miniGames";
import type { ActiveMiniGameType } from "./room";
import type { SocialPrivateStateDto, SocialPublicStateDto } from "./social";

export type MatchStatus = 1 | 2 | 3 | 4 | 5 | 6 | 7 | 8 | 9;
export type RoundType = 1 | 2 | 3 | 4 | 5 | 6 | 7;
export type MatchPlayerStatus = "Active" | "Disconnected" | "Jailed" | "Withdrawn";

export interface MatchPlayerScoreDto {
  playerId: string;
  displayName: string;
  status: MatchPlayerStatus;
  totalCp: number;
  lastRoundCp: number;
  finalRoundCp: number;
  firstPlaceCount: number;
  completedMissionsCount: number;
  rank: number;
  hasCrown: boolean;
  isHotTarget: boolean;
  revealedCharacterKey: string | null;
}

export interface MatchOverviewDto {
  matchId: string;
  roomId: string;
  roomCode: string;
  hostPlayerId: string;
  isMultiRound: boolean;
  status: MatchStatus;
  currentRoundNumber: number;
  totalRounds: number;
  currentRoundType: RoundType;
  currentMiniGame: ActiveMiniGameType;
  currentTwist: ShowTwistType;
  currentTwistLabel: string;
  hideScoresTemporarily: boolean;
  crownHolderPlayerId: string | null;
  hotTargetPlayerId: string | null;
  grandRevealPhase: GrandRevealPhase;
  roundSchedule: ActiveMiniGameType[];
  leaderboard: MatchPlayerScoreDto[];
  eventFeed: string[];
  isChatAllowed: boolean;
  chatChannel: string;
  chatLabelFa: string | null;
}

export interface PhaseTimerDto {
  matchId: string;
  roomCode: string;
  isEnabled: boolean;
  deadlineUtc: string | null;
  durationSeconds: number | null;
  label: string | null;
  serverUtcNow: string;
}

export interface MatchReconnectSnapshotDto {
  overview: MatchOverviewDto;
  timer: PhaseTimerDto;
  findTheSpyPublic: FindTheSpyPublicStateDto | null;
  findTheSpyPrivate: FindTheSpyPrivateInfoDto | null;
  fakeItPublic: FakeItPublicStateDto | null;
  whoWouldPublic: WhoWouldPublicStateDto | null;
  arcadePublic: ArcadePublicStateDto | null;
  arcadePrivate: ArcadePrivateStateDto | null;
  socialPublic: SocialPublicStateDto | null;
  socialPrivate: SocialPrivateStateDto | null;
  rolePrivate: PermanentRolePrivateDto | null;
  grandReveal: GrandRevealStateDto | null;
  recentChat?: ChatMessageDto[];
}
