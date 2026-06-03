import { useEffect, useRef, useState } from "react";
import { useNavigate } from "react-router-dom";
import type { HubConnection } from "@microsoft/signalr";
import { createMatchmakingConnection } from "../signalr";
import { useAuth } from "../auth";
import { useParty } from "../party";
import type { MatchFound, MatchmakingTimeout, QueueStatus } from "../types";

export default function Play() {
  const { user } = useAuth();
  const { party, createParty, joinParty, leaveParty } = useParty();
  const navigate = useNavigate();
  const connRef = useRef<HubConnection | null>(null);
  const pollRef = useRef<number | null>(null);

  const [searching, setSearching] = useState(false);
  const [status, setStatus] = useState<QueueStatus | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [notice, setNotice] = useState<string | null>(null);
  const [inviteInput, setInviteInput] = useState("");

  const isLeader = !party || party.leaderId === user?.playerId;

  function stopPolling() {
    if (pollRef.current) {
      window.clearInterval(pollRef.current);
      pollRef.current = null;
    }
  }

  useEffect(() => {
    return () => {
      stopPolling();
      connRef.current?.stop();
    };
  }, []);

  async function findMatch() {
    setError(null);
    setNotice(null);
    try {
      const conn = createMatchmakingConnection();
      connRef.current = conn;

      conn.on("MatchFound", (match: MatchFound) => {
        stopPolling();
        conn.stop();
        navigate(`/lobby/${match.lobbyId}`);
      });
      conn.on("MatchmakingTimeout", (t: MatchmakingTimeout) => {
        stopPolling();
        conn.stop();
        setSearching(false);
        setNotice(
          `No match found after ${t.waitedSeconds.toFixed(0)}s. Try again or widen your search.`,
        );
      });

      await conn.start();
      const initial = await conn.invoke<QueueStatus>("JoinQueue", { mode: "ranked" });
      setStatus(initial);
      setSearching(true);

      pollRef.current = window.setInterval(async () => {
        try {
          const s = await conn.invoke<QueueStatus>("GetStatus");
          setStatus(s);
          if (!s.inQueue) {
            stopPolling();
            setSearching(false);
          }
        } catch {
          /* reconnecting */
        }
      }, 2000);
    } catch (err) {
      setError(err instanceof Error ? err.message : "Could not join queue");
      setSearching(false);
    }
  }

  async function cancel() {
    stopPolling();
    try {
      await connRef.current?.invoke("LeaveQueue");
    } catch {
      /* ignore */
    }
    await connRef.current?.stop();
    setSearching(false);
    setStatus(null);
  }

  return (
    <div className="play">
      <div className="hero card">
        <h1>Ranked Matchmaking</h1>
        <p className="muted">
          Queuing at <strong>{user?.elo} ELO</strong> in <strong>{user?.region}</strong>.
          Similar-skill players are matched; the search widens the longer you wait.
        </p>

        {!searching ? (
          <button
            className="btn btn-primary btn-lg"
            onClick={findMatch}
            disabled={!isLeader}
            title={isLeader ? "" : "Only the party leader can start matchmaking"}
          >
            {party ? "Find Match (Party)" : "Find Match"}
          </button>
        ) : (
          <div className="searching">
            <div className="spinner" />
            <div className="searching-info">
              <div className="searching-title">Searching for a match…</div>
              <div className="muted">
                Position {(status?.position ?? 0) + 1} of {status?.playersInQueue ?? 1} ·
                waited {status?.waitSeconds?.toFixed(0) ?? 0}s
              </div>
            </div>
            <button className="btn btn-ghost" onClick={cancel}>
              Cancel
            </button>
          </div>
        )}

        {!isLeader && <p className="muted small">Waiting for the party leader to start.</p>}
        {notice && <div className="notice">{notice}</div>}
        {error && <div className="error">{error}</div>}
      </div>

      <div className="card">
        <h3>Party</h3>
        {!party ? (
          <div className="party-create">
            <p className="muted small">Queue with friends — you'll be matched into the same lobby.</p>
            <div className="party-actions">
              <button className="btn btn-primary" onClick={() => createParty()}>
                Create Party
              </button>
              <div className="join-inline">
                <input
                  placeholder="Invite code"
                  value={inviteInput}
                  onChange={(e) => setInviteInput(e.target.value.toUpperCase())}
                />
                <button
                  className="btn btn-ghost"
                  onClick={() => inviteInput && joinParty(inviteInput)}
                >
                  Join
                </button>
              </div>
            </div>
          </div>
        ) : (
          <div className="party-view">
            <div className="party-code">
              Invite code: <span className="join-code">{party.inviteCode}</span>
              <span className="muted small"> ({party.members.length}/{party.maxSize})</span>
            </div>
            <ul className="player-list">
              {party.members.map((m) => (
                <li key={m.playerId} className="player-row">
                  <span className="player-name">
                    {m.username}
                    {m.isLeader && <span className="host-tag">LEADER</span>}
                    {m.playerId === user?.playerId && <span className="you-tag">YOU</span>}
                  </span>
                  <span className="player-elo">{m.elo} ELO</span>
                </li>
              ))}
            </ul>
            <button className="btn btn-ghost" onClick={() => leaveParty()}>
              Leave Party
            </button>
          </div>
        )}
      </div>
    </div>
  );
}
