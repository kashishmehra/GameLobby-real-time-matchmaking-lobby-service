import { useEffect, useState } from "react";
import { api } from "../api";
import { useAuth } from "../auth";
import type { LeaderboardEntry } from "../types";

type Tab = "global" | "weekly";

export default function Leaderboard() {
  const { user } = useAuth();
  const [entries, setEntries] = useState<LeaderboardEntry[]>([]);
  const [error, setError] = useState<string | null>(null);
  const [tab, setTab] = useState<Tab>("global");

  async function load(which: Tab) {
    setError(null);
    try {
      setEntries(which === "global" ? await api.leaderboard(100) : await api.weeklyLeaderboard(100));
    } catch (e) {
      setError(e instanceof Error ? e.message : "Failed to load leaderboard");
    }
  }

  useEffect(() => {
    load(tab);
  }, [tab]);

  return (
    <div className="leaderboard">
      <div className="card">
        <div className="lobby-header">
          <h1>Leaderboard</h1>
          <button className="btn btn-ghost" onClick={() => load(tab)}>
            Refresh
          </button>
        </div>
        <div className="tabs">
          <button
            className={tab === "global" ? "tab active" : "tab"}
            onClick={() => setTab("global")}
          >
            Global
          </button>
          <button
            className={tab === "weekly" ? "tab active" : "tab"}
            onClick={() => setTab("weekly")}
          >
            Weekly
          </button>
        </div>
        <p className="muted small">
          {tab === "global"
            ? "Top players by Elo — cached in Redis (sorted set)."
            : "Elo points gained this week — resets every Monday (ISO week)."}
        </p>
        {error && <div className="error">{error}</div>}
        <table className="leaderboard-table">
          <thead>
            <tr>
              <th>#</th>
              <th>Player</th>
              <th>ELO</th>
            </tr>
          </thead>
          <tbody>
            {entries.map((e) => (
              <tr
                key={e.playerId}
                className={e.playerId === user?.playerId ? "me-row" : ""}
              >
                <td className="rank">
                  {e.rank <= 3 ? ["🥇", "🥈", "🥉"][e.rank - 1] : e.rank}
                </td>
                <td>{e.username}</td>
                <td className="elo-cell">{e.elo}</td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
    </div>
  );
}
