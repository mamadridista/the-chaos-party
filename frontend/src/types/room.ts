export type RoomStatus = 1 | 2 | 3 | 4 | 5;
export type PlayerStatus = 1 | 2;

export interface RoomPlayerDto {
  playerId: string;
  displayName: string;
  isHost: boolean;
  status: PlayerStatus;
  joinedAt: string;
}

export interface RoomDto {
  id: string;
  code: string;
  status: RoomStatus;
  hostPlayerId: string;
  createdAt: string;
  players: RoomPlayerDto[];
}

export type ActiveMiniGameType =
  | 1 | 2 | 3 | 4 | 5 | 6 | 7 | 8 | 9 | 10 | 11 | 12 | 13 | 14 | 15;
