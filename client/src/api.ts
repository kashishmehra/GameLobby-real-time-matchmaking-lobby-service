import type {
  AuthResponse,
  GameSession,
  LeaderboardEntry,
  LobbyState,
  MatchHistoryItem,
  PlayerProfile,
} from "./types";

const TOKEN_KEY = "gamelobby.token";

export const tokenStore = {
  get: () => localStorage.getItem(TOKEN_KEY),
  set: (t: string) => localStorage.setItem(TOKEN_KEY, t),
  clear: () => localStorage.removeItem(TOKEN_KEY),
};

async function request<T>(path: string, options: RequestInit = {}): Promise<T> {
  const token = tokenStore.get();
  const headers: Record<string, string> = {
    "Content-Type": "application/json",
    ...(options.headers as Record<string, string>),
  };
  if (token) headers["Authorization"] = `Bearer ${token}`;

  const res = await fetch(path, { ...options, headers });
  if (!res.ok) {
    const text = await res.text();
    throw new Error(text || `${res.status} ${res.statusText}`);
  }
  if (res.status === 204) return undefined as T;
  const contentType = res.headers.get("content-type") ?? "";
  return contentType.includes("application/json")
    ? ((await res.json()) as T)
    : (undefined as T);
}

export const api = {
  register: (body: {
    username: string;
    email: string;
    password: string;
    region: string;
  }) =>
    request<AuthResponse>("/api/auth/register", {
      method: "POST",
      body: JSON.stringify(body),
    }),

  login: (body: { username: string; password: string }) =>
    request<AuthResponse>("/api/auth/login", {
      method: "POST",
      body: JSON.stringify(body),
    }),

  me: () => request<PlayerProfile>("/api/players/me"),

  player: (id: string) => request<PlayerProfile>(`/api/players/${id}`),

  updatePlayer: (id: string, body: { displayName?: string; avatarUrl?: string }) =>
    request<PlayerProfile>(`/api/players/${id}`, {
      method: "PUT",
      body: JSON.stringify(body),
    }),

  matchHistory: (id: string, count = 20) =>
    request<MatchHistoryItem[]>(`/api/players/${id}/matches?count=${count}`),

  leaderboard: (count = 100) =>
    request<LeaderboardEntry[]>(`/api/leaderboard?count=${count}`),

  weeklyLeaderboard: (count = 100) =>
    request<LeaderboardEntry[]>(`/api/leaderboard/weekly?count=${count}`),

  session: (id: string) => request<GameSession>(`/api/sessions/${id}`),

  lobby: (id: string) => request<LobbyState>(`/api/lobbies/${id}`),

  submitResult: (body: {
    sessionId: string;
    results: { playerId: string; kills: number; deaths: number; won: boolean }[];
  }) =>
    request<PlayerProfile[]>("/api/matches/result", {
      method: "POST",
      body: JSON.stringify(body),
    }),
};
