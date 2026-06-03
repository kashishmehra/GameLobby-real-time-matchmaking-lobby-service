import { useEffect, useState } from "react";
import { Link } from "react-router-dom";
import { api } from "../api";
import type { PlayerProfile } from "../types";

export default function Profile() {
  const [profile, setProfile] = useState<PlayerProfile | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [editing, setEditing] = useState(false);
  const [displayName, setDisplayName] = useState("");
  const [avatarUrl, setAvatarUrl] = useState("");
  const [saving, setSaving] = useState(false);

  useEffect(() => {
    api
      .me()
      .then((p) => {
        setProfile(p);
        setDisplayName(p.username);
        setAvatarUrl(p.avatarUrl ?? "");
      })
      .catch((e) => setError(e instanceof Error ? e.message : "Failed to load profile"));
  }, []);

  async function save() {
    if (!profile) return;
    setSaving(true);
    setError(null);
    try {
      const updated = await api.updatePlayer(profile.id, { displayName, avatarUrl });
      setProfile(updated);
      setEditing(false);
    } catch (e) {
      setError(e instanceof Error ? e.message : "Could not save profile");
    } finally {
      setSaving(false);
    }
  }

  if (error && !profile) return <div className="error">{error}</div>;
  if (!profile) return <div className="card">Loading profile…</div>;

  const stats = [
    { label: "ELO", value: profile.elo },
    { label: "Region", value: profile.region },
    { label: "Wins", value: profile.wins },
    { label: "Losses", value: profile.losses },
    { label: "Win Rate", value: `${(profile.winRate * 100).toFixed(1)}%` },
    { label: "K/D", value: profile.killDeathRatio.toFixed(2) },
    { label: "Kills", value: profile.kills },
    { label: "Deaths", value: profile.deaths },
    { label: "Games", value: profile.gamesPlayed },
    { label: "Playtime", value: `${profile.playtimeMinutes} min` },
  ];

  return (
    <div className="profile">
      <div className="card">
        <div className="profile-head">
          <div className="avatar">
            {profile.avatarUrl ? (
              <img src={profile.avatarUrl} alt={profile.username} />
            ) : (
              <span>{profile.username.slice(0, 2).toUpperCase()}</span>
            )}
          </div>
          <div className="profile-title">
            <h1>{profile.username}</h1>
            <p className="muted">Player profile & lifetime stats</p>
          </div>
          <div className="profile-head-actions">
            <button className="btn btn-ghost" onClick={() => setEditing((v) => !v)}>
              {editing ? "Cancel" : "Edit"}
            </button>
            <Link className="btn btn-ghost" to="/history">
              Match History
            </Link>
          </div>
        </div>

        {editing && (
          <div className="edit-form">
            <label>
              Display name
              <input value={displayName} onChange={(e) => setDisplayName(e.target.value)} />
            </label>
            <label>
              Avatar URL
              <input
                value={avatarUrl}
                onChange={(e) => setAvatarUrl(e.target.value)}
                placeholder="https://…"
              />
            </label>
            {error && <div className="error">{error}</div>}
            <button className="btn btn-primary" onClick={save} disabled={saving}>
              {saving ? "Saving…" : "Save"}
            </button>
          </div>
        )}

        <div className="stat-grid">
          {stats.map((s) => (
            <div key={s.label} className="stat">
              <div className="stat-value">{s.value}</div>
              <div className="stat-label">{s.label}</div>
            </div>
          ))}
        </div>
      </div>
    </div>
  );
}
