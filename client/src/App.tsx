import { Navigate, Route, Routes } from "react-router-dom";
import { type ReactNode } from "react";
import { useAuth } from "./auth";
import Nav from "./components/Nav";
import Login from "./pages/Login";
import Play from "./pages/Play";
import Lobby from "./pages/Lobby";
import Session from "./pages/Session";
import Profile from "./pages/Profile";
import Leaderboard from "./pages/Leaderboard";
import MatchHistory from "./pages/MatchHistory";

function Protected({ children }: { children: ReactNode }) {
  const { user, ready } = useAuth();
  if (!ready) return <div className="container">Loading…</div>;
  return user ? <>{children}</> : <Navigate to="/login" replace />;
}

export default function App() {
  const { user } = useAuth();
  return (
    <div className="app">
      {user && <Nav />}
      <main className="container">
        <Routes>
          <Route path="/login" element={<Login />} />
          <Route
            path="/"
            element={
              <Protected>
                <Play />
              </Protected>
            }
          />
          <Route
            path="/lobby/:lobbyId"
            element={
              <Protected>
                <Lobby />
              </Protected>
            }
          />
          <Route
            path="/session/:sessionId"
            element={
              <Protected>
                <Session />
              </Protected>
            }
          />
          <Route
            path="/profile"
            element={
              <Protected>
                <Profile />
              </Protected>
            }
          />
          <Route
            path="/leaderboard"
            element={
              <Protected>
                <Leaderboard />
              </Protected>
            }
          />
          <Route
            path="/history"
            element={
              <Protected>
                <MatchHistory />
              </Protected>
            }
          />
          <Route path="*" element={<Navigate to="/" replace />} />
        </Routes>
      </main>
    </div>
  );
}
