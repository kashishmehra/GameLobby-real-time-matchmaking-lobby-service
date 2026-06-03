import {
  createContext,
  useContext,
  useEffect,
  useMemo,
  useState,
  type ReactNode,
} from "react";
import { api, tokenStore } from "./api";
import type { AuthResponse } from "./types";

interface AuthUser {
  playerId: string;
  username: string;
  elo: number;
  region: string;
}

interface AuthContextValue {
  user: AuthUser | null;
  ready: boolean;
  login: (username: string, password: string) => Promise<void>;
  register: (
    username: string,
    email: string,
    password: string,
    region: string,
  ) => Promise<void>;
  logout: () => void;
}

const AuthContext = createContext<AuthContextValue | null>(null);

function decodeUser(token: string): AuthUser | null {
  try {
    const payload = JSON.parse(atob(token.split(".")[1]));
    return {
      playerId:
        payload["nameid"] ??
        payload[
          "http://schemas.xmlsoap.org/ws/2005/05/identity/claims/nameidentifier"
        ],
      username:
        payload["unique_name"] ??
        payload["http://schemas.xmlsoap.org/ws/2005/05/identity/claims/name"],
      elo: Number(payload["elo"] ?? 1200),
      region: payload["region"] ?? "us-east",
    };
  } catch {
    return null;
  }
}

export function AuthProvider({ children }: { children: ReactNode }) {
  const [user, setUser] = useState<AuthUser | null>(null);
  const [ready, setReady] = useState(false);

  useEffect(() => {
    const token = tokenStore.get();
    if (token) setUser(decodeUser(token));
    setReady(true);
  }, []);

  function applyAuth(res: AuthResponse) {
    tokenStore.set(res.token);
    setUser({
      playerId: res.playerId,
      username: res.username,
      elo: res.elo,
      region: res.region,
    });
  }

  const value = useMemo<AuthContextValue>(
    () => ({
      user,
      ready,
      login: async (username, password) => {
        applyAuth(await api.login({ username, password }));
      },
      register: async (username, email, password, region) => {
        applyAuth(await api.register({ username, email, password, region }));
      },
      logout: () => {
        tokenStore.clear();
        setUser(null);
      },
    }),
    [user, ready],
  );

  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>;
}

export function useAuth() {
  const ctx = useContext(AuthContext);
  if (!ctx) throw new Error("useAuth must be used within AuthProvider");
  return ctx;
}
