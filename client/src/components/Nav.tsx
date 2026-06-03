import { NavLink, useNavigate } from "react-router-dom";
import { useAuth } from "../auth";

export default function Nav() {
  const { user, logout } = useAuth();
  const navigate = useNavigate();

  return (
    <header className="nav">
      <div className="nav-brand">
        <span className="logo">◆</span> GameLobby
      </div>
      <nav className="nav-links">
        <NavLink to="/">Play</NavLink>
        <NavLink to="/leaderboard">Leaderboard</NavLink>
        <NavLink to="/history">History</NavLink>
        <NavLink to="/profile">Profile</NavLink>
      </nav>
      <div className="nav-user">
        <span className="elo-badge">{user?.elo} ELO</span>
        <span className="username">{user?.username}</span>
        <button
          className="btn btn-ghost"
          onClick={() => {
            logout();
            navigate("/login");
          }}
        >
          Logout
        </button>
      </div>
    </header>
  );
}
