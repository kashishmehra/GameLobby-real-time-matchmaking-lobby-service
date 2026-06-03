import { useEffect, useRef, useState } from "react";
import { useNavigate, useParams } from "react-router-dom";
import type { HubConnection } from "@microsoft/signalr";
import { createLobbyConnection } from "../signalr";
import { useAuth } from "../auth";
import type { ChatMessage, Countdown, GameSession, LobbyState } from "../types";

const STATUS_LABEL: Record<number, string> = {
  0: "Forming",
  1: "Ready",
  2: "In Game",
  3: "Completed",
  4: "Cancelled",
};

export default function Lobby() {
  const { lobbyId } = useParams();
  const { user } = useAuth();
  const navigate = useNavigate();
  const connRef = useRef<HubConnection | null>(null);

  const [state, setState] = useState<LobbyState | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [messages, setMessages] = useState<ChatMessage[]>([]);
  const [chatInput, setChatInput] = useState("");
  const [countdown, setCountdown] = useState<number | null>(null);

  useEffect(() => {
    if (!lobbyId) return;
    let active = true;
    const conn = createLobbyConnection();
    connRef.current = conn;

    conn.on("LobbyState", (s: LobbyState) => active && setState(s));
    conn.on("ReceiveMessage", (m: ChatMessage) =>
      active && setMessages((prev) => [...prev.slice(-49), m]),
    );
    conn.on("GameStarting", (session: GameSession) => navigate(`/session/${session.sessionId}`));
    conn.on("CountdownStarted", (c: Countdown) => active && setCountdown(c.seconds));
    conn.on("CountdownCancelled", () => active && setCountdown(null));
    conn.on("Kicked", () => {
      alert("You were removed from the lobby by the host.");
      navigate("/");
    });
    conn.onreconnected(() => conn.invoke("JoinLobby", lobbyId).catch(() => {}));

    conn
      .start()
      .then(() => conn.invoke<LobbyState>("JoinLobby", lobbyId))
      .then((s) => active && setState(s))
      .catch((e) => active && setError(e instanceof Error ? e.message : "Join failed"));

    return () => {
      active = false;
      conn.stop();
    };
  }, [lobbyId, navigate]);

  // Local countdown ticker.
  useEffect(() => {
    if (countdown === null) return;
    if (countdown <= 0) return;
    const t = window.setTimeout(() => setCountdown((c) => (c === null ? null : c - 1)), 1000);
    return () => window.clearTimeout(t);
  }, [countdown]);

  const me = state?.players.find((p) => p.playerId === user?.playerId);
  const isHost = me?.isHost ?? false;
  const allReady = (state?.players.length ?? 0) > 0 && state!.players.every((p) => p.isReady);

  async function toggleReady() {
    try {
      await connRef.current?.invoke("SetReady", lobbyId, !me?.isReady);
    } catch (e) {
      setError(e instanceof Error ? e.message : "Could not set ready");
    }
  }

  async function startGame() {
    try {
      await connRef.current?.invoke("StartGame", lobbyId);
    } catch (e) {
      setError(e instanceof Error ? e.message : "Could not start game");
    }
  }

  async function kick(targetId: string) {
    try {
      await connRef.current?.invoke("KickPlayer", lobbyId, targetId);
    } catch (e) {
      setError(e instanceof Error ? e.message : "Could not kick player");
    }
  }

  async function sendChat(e: React.FormEvent) {
    e.preventDefault();
    const text = chatInput.trim();
    if (!text) return;
    setChatInput("");
    await connRef.current?.invoke("SendMessage", lobbyId, text);
  }

  if (!state) {
    return (
      <div className="card">
        <p>Joining lobby…</p>
        {error && <div className="error">{error}</div>}
      </div>
    );
  }

  return (
    <div className="lobby">
      <div className="card">
        <div className="lobby-header">
          <div>
            <h1>Lobby</h1>
            <p className="muted">
              {state.mode} · {state.region} · avg {state.averageElo} ELO ·{" "}
              <span className={`pill status-${state.status}`}>{STATUS_LABEL[state.status]}</span>
            </p>
          </div>
          <div className="lobby-count">
            {state.players.length}/{state.maxPlayers}
          </div>
        </div>

        {countdown !== null && (
          <div className="countdown">Auto-starting in {countdown}s…</div>
        )}

        <ul className="player-list">
          {state.players.map((p) => (
            <li key={p.playerId} className="player-row">
              <span className="player-name">
                {p.username}
                {p.isHost && <span className="host-tag">HOST</span>}
                {p.playerId === user?.playerId && <span className="you-tag">YOU</span>}
              </span>
              <span className="player-elo">{p.elo} ELO</span>
              <span className={p.isReady ? "ready yes" : "ready no"}>
                {p.isReady ? "Ready" : "Not ready"}
              </span>
              {isHost && p.playerId !== user?.playerId && (
                <button className="btn btn-ghost btn-xs" onClick={() => kick(p.playerId)}>
                  Kick
                </button>
              )}
            </li>
          ))}
        </ul>

        {error && <div className="error">{error}</div>}

        <div className="lobby-actions">
          <button
            className={me?.isReady ? "btn btn-ghost" : "btn btn-primary"}
            onClick={toggleReady}
          >
            {me?.isReady ? "Unready" : "Ready Up"}
          </button>
          {isHost && (
            <button
              className="btn btn-primary"
              disabled={!allReady}
              onClick={startGame}
              title={allReady ? "" : "Everyone must be ready"}
            >
              Start Game
            </button>
          )}
        </div>
      </div>

      <div className="card chat">
        <h3>Lobby Chat</h3>
        <div className="chat-log">
          {messages.length === 0 && <p className="muted small">No messages yet. Say hi!</p>}
          {messages.map((m, i) => (
            <div key={i} className="chat-msg">
              <span className="chat-sender">{m.sender}:</span> {m.message}
            </div>
          ))}
        </div>
        <form className="chat-input" onSubmit={sendChat}>
          <input
            value={chatInput}
            onChange={(e) => setChatInput(e.target.value)}
            placeholder="Type a message…"
            maxLength={500}
          />
          <button className="btn btn-primary" type="submit">
            Send
          </button>
        </form>
      </div>
    </div>
  );
}
