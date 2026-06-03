import { useEffect, useState } from "react";
import { api } from "../api";
import { useAuth } from "../auth";
import type { MatchHistoryItem } from "../types";

export default function MatchHistory() {
  const { user } = useAuth();
  const [items, setItems] = useState<MatchHistoryItem[]>([]);
  const [error, setError] = useState<string | null>(null);
  const [loading, setLoading] = useState(true);

  useEffect(() => {
    if (!user) return;
    api
      .matchHistory(user.playerId, 50)
      .then(setItems)
      .catch((e) => setError(e instanceof Error ? e.message : "Failed to load history"))
      .finally(() => setLoading(false));
  }, [user]);

  return (
    <div className="card">
      <h1>Match History</h1>
      <p className="muted small">Your most recent games and Elo changes.</p>
      {error && <div className="error">{error}</div>}
      {loading ? (
        <p className="muted">Loading…</p>
      ) : items.length === 0 ? (
        <p className="muted">No matches yet — queue up and play one!</p>
      ) : (
        <table className="scoreboard">
          <thead>
            <tr>
              <th>Result</th>
              <th>Mode</th>
              <th>K/D</th>
              <th>Elo</th>
              <th>Date</th>
            </tr>
          </thead>
          <tbody>
            {items.map((m) => {
              const delta = m.eloAfter - m.eloBefore;
              return (
                <tr key={m.sessionId}>
                  <td>
                    <span className={m.won ? "ready yes" : "ready no"}>
                      {m.won ? "WIN" : "LOSS"}
                    </span>
                  </td>
                  <td>{m.mode}</td>
                  <td>
                    {m.kills}/{m.deaths}
                  </td>
                  <td>
                    {m.eloAfter}{" "}
                    <span className={delta >= 0 ? "delta-up" : "delta-down"}>
                      ({delta >= 0 ? "+" : ""}
                      {delta})
                    </span>
                  </td>
                  <td className="muted small">{new Date(m.playedAt).toLocaleString()}</td>
                </tr>
              );
            })}
          </tbody>
        </table>
      )}
    </div>
  );
}
