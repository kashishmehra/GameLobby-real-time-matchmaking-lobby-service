import { useState } from "react";
import { useNavigate } from "react-router-dom";
import { useAuth } from "../auth";

const REGIONS = ["us-east", "us-west", "eu-west"];

export default function Login() {
  const { login, register } = useAuth();
  const navigate = useNavigate();

  const [mode, setMode] = useState<"login" | "register">("login");
  const [username, setUsername] = useState("");
  const [email, setEmail] = useState("");
  const [password, setPassword] = useState("");
  const [region, setRegion] = useState("us-east");
  const [error, setError] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);

  async function submit(e: React.FormEvent) {
    e.preventDefault();
    setError(null);
    setBusy(true);
    try {
      if (mode === "login") await login(username, password);
      else await register(username, email, password, region);
      navigate("/");
    } catch (err) {
      setError(err instanceof Error ? err.message : "Something went wrong");
    } finally {
      setBusy(false);
    }
  }

  return (
    <div className="auth-screen">
      <div className="card auth-card">
        <h1 className="auth-title">
          <span className="logo">◆</span> GameLobby
        </h1>
        <p className="muted">Real-time matchmaking, lobbies & ranked Elo.</p>

        <div className="tabs">
          <button
            className={mode === "login" ? "tab active" : "tab"}
            onClick={() => setMode("login")}
          >
            Login
          </button>
          <button
            className={mode === "register" ? "tab active" : "tab"}
            onClick={() => setMode("register")}
          >
            Register
          </button>
        </div>

        <form onSubmit={submit} className="form">
          <label>
            Username
            <input
              value={username}
              onChange={(e) => setUsername(e.target.value)}
              placeholder="Maverick"
              required
            />
          </label>

          {mode === "register" && (
            <>
              <label>
                Email
                <input
                  type="email"
                  value={email}
                  onChange={(e) => setEmail(e.target.value)}
                  placeholder="you@demo.gg"
                  required
                />
              </label>
              <label>
                Region
                <select value={region} onChange={(e) => setRegion(e.target.value)}>
                  {REGIONS.map((r) => (
                    <option key={r} value={r}>
                      {r}
                    </option>
                  ))}
                </select>
              </label>
            </>
          )}

          <label>
            Password
            <input
              type="password"
              value={password}
              onChange={(e) => setPassword(e.target.value)}
              placeholder="password123"
              required
            />
          </label>

          {error && <div className="error">{error}</div>}

          <button className="btn btn-primary" disabled={busy}>
            {busy ? "Please wait…" : mode === "login" ? "Enter Lobby" : "Create Account"}
          </button>
        </form>

        <p className="muted small">
          Demo accounts: any seeded name (e.g. <code>Maverick</code>) /{" "}
          <code>password123</code>
        </p>
      </div>
    </div>
  );
}
