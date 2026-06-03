import { useEffect, useState } from "react";
import { Link, useParams } from "react-router-dom";
import { api } from "../api";
import type { GameSession, LobbyState, PlayerProfile } from "../types";

interface Scoreboard {
  playerId: string;
  username: string;
  kills: number;
  deaths: number;
  won: boolean;
}

function simulateScoreboard(lobby: LobbyState): Scoreboard[] {
  const winnerId = lobby.players[Math.floor(Math.random() * lobby.players.length)].playerId;
  return lobby.players.map((p) => ({
    playerId: p.playerId,
    username: p.username,
    kills: Math.floor(Math.random() * 25),
    deaths: Math.floor(Math.random() * 25),
    won: p.playerId === winnerId,
  }));
}

export default function Session() {
  const { sessionId } = useParams();
  const [session, setSession] = useState<GameSession | null>(null);
  const [board, setBoard] = useState<Scoreboard[]>([]);
  const [results, setResults] = useState<PlayerProfile[] | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);

  useEffect(() => {
    if (!sessionId) return;
    (async () => {
      try {
        const s = await api.session(sessionId);
        setSession(s);
        const lobby = await api.lobby(s.lobbyId);
        setBoard(simulateScoreboard(lobby));
      } catch (e) {
        setError(e instanceof Error ? e.message : "Could not load session");
      }
    })();
  }, [sessionId]);

  function setWinner(playerId: string) {
    setBoard((b) => b.map((r) => ({ ...r, won: r.playerId === playerId })));
  }

  function edit(playerId: string, field: "kills" | "deaths", value: number) {
    setBoard((b) =>
      b.map((r) => (r.playerId === playerId ? { ...r, [field]: Math.max(0, value) } : r)),
    );
  }

  async function submit() {
    if (!session) return;
    setBusy(true);
    setError(null);
    try {
      const updated = await api.submitResult({
        sessionId: session.sessionId,
        results: board.map((r) => ({
          playerId: r.playerId,
          kills: r.kills,
          deaths: r.deaths,
          won: r.won,
        })),
      });
      setResults(updated);
    } catch (e) {
      setError(e instanceof Error ? e.message : "Could not submit results");
    } finally {
      setBusy(false);
    }
  }

  if (!session) {
    return (
      <div className="card">
        <p>Loading session…</p>
        {error && <div className="error">{error}</div>}
      </div>
    );
  }

  return (
    <div className="session">
      <div className="card">
        <h1>Match In Progress</h1>
        <p className="muted">
          Join code: <span className="join-code">{session.joinCode}</span>
        </p>

        {!results ? (
          <>
            <p className="muted small">
              This screen simulates the end-of-match scoreboard. Adjust the numbers,
              pick the winner, and submit to update stats, Elo & the leaderboard.
            </p>
            <table className="scoreboard">
              <thead>
                <tr>
                  <th>Player</th>
                  <th>Kills</th>
                  <th>Deaths</th>
                  <th>Winner</th>
                </tr>
              </thead>
              <tbody>
                {board.map((r) => (
                  <tr key={r.playerId}>
                    <td>{r.username}</td>
                    <td>
                      <input
                        type="number"
                        value={r.kills}
                        min={0}
                        onChange={(e) => edit(r.playerId, "kills", +e.target.value)}
                      />
                    </td>
                    <td>
                      <input
                        type="number"
                        value={r.deaths}
                        min={0}
                        onChange={(e) => edit(r.playerId, "deaths", +e.target.value)}
                      />
                    </td>
                    <td>
                      <input
                        type="radio"
                        name="winner"
                        checked={r.won}
                        onChange={() => setWinner(r.playerId)}
                      />
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
            {error && <div className="error">{error}</div>}
            <button className="btn btn-primary" onClick={submit} disabled={busy}>
              {busy ? "Submitting…" : "End Match & Submit Results"}
            </button>
          </>
        ) : (
          <>
            <h3>Updated Ratings</h3>
            <table className="scoreboard">
              <thead>
                <tr>
                  <th>Player</th>
                  <th>ELO</th>
                  <th>W/L</th>
                  <th>K/D</th>
                </tr>
              </thead>
              <tbody>
                {results.map((p) => (
                  <tr key={p.id}>
                    <td>{p.username}</td>
                    <td className="elo-cell">{p.elo}</td>
                    <td>
                      {p.wins}/{p.losses}
                    </td>
                    <td>{p.killDeathRatio.toFixed(2)}</td>
                  </tr>
                ))}
              </tbody>
            </table>
            <div className="lobby-actions">
              <Link className="btn btn-primary" to="/">
                Back to Matchmaking
              </Link>
              <Link className="btn btn-ghost" to="/leaderboard">
                View Leaderboard
              </Link>
            </div>
          </>
        )}
      </div>
    </div>
  );
}
