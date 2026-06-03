export interface AuthResponse {
  token: string;
  playerId: string;
  username: string;
  elo: number;
  region: string;
}

export interface PlayerProfile {
  id: string;
  username: string;
  elo: number;
  region: string;
  avatarUrl: string | null;
  wins: number;
  losses: number;
  kills: number;
  deaths: number;
  playtimeMinutes: number;
  gamesPlayed: number;
  winRate: number;
  killDeathRatio: number;
}

export interface LeaderboardEntry {
  rank: number;
  playerId: string;
  username: string;
  elo: number;
}

export interface QueueStatus {
  inQueue: boolean;
  position: number;
  playersInQueue: number;
  waitSeconds: number;
}

export interface LobbyMember {
  playerId: string;
  username: string;
  elo: number;
  isReady: boolean;
  isHost: boolean;
}

export type LobbyStatus = 0 | 1 | 2 | 3 | 4;

export interface LobbyState {
  lobbyId: string;
  mode: string;
  region: string;
  status: LobbyStatus;
  maxPlayers: number;
  averageElo: number;
  players: LobbyMember[];
}

export interface MatchFound {
  lobbyId: string;
  mode: string;
  region: string;
  averageElo: number;
  players: LobbyMember[];
}

export interface GameSession {
  sessionId: string;
  lobbyId: string;
  joinCode: string;
  status: number;
  startedAt: string;
}

export interface MatchHistoryItem {
  sessionId: string;
  mode: string;
  playedAt: string;
  won: boolean;
  kills: number;
  deaths: number;
  eloBefore: number;
  eloAfter: number;
}

export interface ChatMessage {
  sender: string;
  message: string;
  sentAt: string;
}

export interface Countdown {
  lobbyId: string;
  seconds: number;
}

export interface MatchmakingTimeout {
  mode: string;
  region: string;
  waitedSeconds: number;
}

export interface PartyMember {
  playerId: string;
  username: string;
  elo: number;
  isLeader: boolean;
}

export interface PartyState {
  partyId: string;
  inviteCode: string;
  leaderId: string;
  region: string;
  maxSize: number;
  members: PartyMember[];
}
