// End-to-end integration test for the real-time flow:
// register 4 players -> queue -> MatchFound -> lobby -> ready -> StartGame -> submit results.
import {
  HubConnectionBuilder,
  HttpTransportType,
  LogLevel,
} from "@microsoft/signalr";

const API = "http://localhost:5080";
const N = 4;
const stamp = Date.now().toString().slice(-6);

async function jpost(path, body, token) {
  const res = await fetch(API + path, {
    method: "POST",
    headers: {
      "Content-Type": "application/json",
      ...(token ? { Authorization: `Bearer ${token}` } : {}),
    },
    body: JSON.stringify(body),
  });
  if (!res.ok) throw new Error(`${path} -> ${res.status} ${await res.text()}`);
  return res.json();
}

function hub(path, token) {
  return new HubConnectionBuilder()
    .withUrl(API + path, {
      accessTokenFactory: () => token,
      transport: HttpTransportType.LongPolling,
    })
    .configureLogging(LogLevel.None)
    .build();
}

const once = (conn, event) =>
  new Promise((resolve) => conn.on(event, (arg) => resolve(arg)));

async function main() {
  console.log(`\n1) Registering ${N} players (us-east, 1200 Elo)...`);
  const players = [];
  for (let i = 0; i < N; i++) {
    const username = `e2e_${stamp}_${i}`;
    const auth = await jpost("/api/auth/register", {
      username,
      email: `${username}@test.gg`,
      password: "password123",
      region: "us-east",
    });
    players.push(auth);
    console.log(`   - ${auth.username} (${auth.elo} Elo)`);
  }

  console.log("\n2) Connecting to matchmaking hub and queuing...");
  const mm = players.map((p) => hub("/hubs/matchmaking", p.token));
  const matchFound = mm.map((c) => once(c, "MatchFound"));
  for (const c of mm) await c.start();
  for (const c of mm) await c.invoke("JoinQueue", { mode: "ranked" });

  console.log("   waiting for MatchFound...");
  const matches = await Promise.all(matchFound);
  const lobbyId = matches[0].lobbyId;
  const allSameLobby = matches.every((m) => m.lobbyId === lobbyId);
  console.log(
    `   MatchFound -> lobby ${lobbyId} (avg ${matches[0].averageElo} Elo, all-same-lobby=${allSameLobby})`,
  );
  for (const c of mm) await c.stop();

  console.log("\n3) Joining lobby, readying up, host starting game...");
  const lobby = players.map((p) => hub("/hubs/lobby", p.token));
  const starting = once(lobby[0], "GameStarting");
  for (const c of lobby) await c.start();
  let state;
  for (const c of lobby) state = await c.invoke("JoinLobby", lobbyId);
  for (let i = 0; i < lobby.length; i++)
    await lobby[i].invoke("SetReady", lobbyId, true);

  const host = state.players.find((p) => p.isHost);
  const hostConn = lobby[players.findIndex((p) => p.playerId === host.playerId)];
  await hostConn.invoke("StartGame", lobbyId);

  const session = await starting;
  console.log(`   GameStarting -> session ${session.sessionId} (code ${session.joinCode})`);
  for (const c of lobby) await c.stop();

  console.log("\n4) Submitting match results (player 0 wins)...");
  const results = players.map((p, i) => ({
    playerId: p.playerId,
    kills: 10 + i,
    deaths: 5 + i,
    won: i === 0,
  }));
  const updated = await jpost(
    "/api/matches/result",
    { sessionId: session.sessionId, results },
    players[0].token,
  );
  for (const u of updated)
    console.log(`   - ${u.username}: Elo ${u.elo}, W/L ${u.wins}/${u.losses}, K/D ${u.killDeathRatio}`);

  const winner = updated.find((u) => u.username === players[0].username);
  const loser = updated.find((u) => u.username === players[1].username);
  console.log(
    `\nRESULT: winner Elo ${winner.elo} (>1200 expected), loser Elo ${loser.elo} (<1200 expected).`,
  );
  console.log(
    winner.elo > 1200 && loser.elo < 1200
      ? "PASS ✅  full matchmaking -> lobby -> session -> Elo update loop works."
      : "CHECK ⚠️  Elo did not move as expected.",
  );
}

main().catch((e) => {
  console.error("E2E FAILED:", e.message);
  process.exit(1);
});
