import {
  createContext,
  useContext,
  useEffect,
  useRef,
  useState,
  type ReactNode,
} from "react";
import type { HubConnection } from "@microsoft/signalr";
import { createPartyConnection } from "./signalr";
import { useAuth } from "./auth";
import type { PartyState } from "./types";

interface PartyContextValue {
  party: PartyState | null;
  createParty: () => Promise<void>;
  joinParty: (inviteCode: string) => Promise<void>;
  leaveParty: () => Promise<void>;
}

const PartyContext = createContext<PartyContextValue | null>(null);

export function PartyProvider({ children }: { children: ReactNode }) {
  const { user } = useAuth();
  const connRef = useRef<HubConnection | null>(null);
  const [party, setParty] = useState<PartyState | null>(null);

  useEffect(() => {
    if (!user) {
      connRef.current?.stop();
      connRef.current = null;
      setParty(null);
      return;
    }

    const conn = createPartyConnection();
    connRef.current = conn;
    conn.on("PartyState", (p: PartyState) => setParty(p));
    conn.on("PartyDisbanded", () => setParty(null));

    conn
      .start()
      .then(() => conn.invoke<PartyState | null>("GetParty"))
      .then((p) => setParty(p ?? null))
      .catch(() => {});

    return () => {
      conn.stop();
    };
  }, [user]);

  const value: PartyContextValue = {
    party,
    createParty: async () => {
      await connRef.current?.invoke("CreateParty");
    },
    joinParty: async (inviteCode: string) => {
      await connRef.current?.invoke("JoinParty", { inviteCode });
    },
    leaveParty: async () => {
      await connRef.current?.invoke("LeaveParty");
      setParty(null);
    },
  };

  return <PartyContext.Provider value={value}>{children}</PartyContext.Provider>;
}

export function useParty() {
  const ctx = useContext(PartyContext);
  if (!ctx) throw new Error("useParty must be used within PartyProvider");
  return ctx;
}
