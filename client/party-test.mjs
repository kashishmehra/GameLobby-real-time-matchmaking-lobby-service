// Smoke test for the party flow: 2 players form a party, the leader queues the whole party,
// 2 solos also queue -> a 4-player match forms and the party lands together.
import { HubConnectionBuilder, HttpTransportType, LogLevel } from "@microsoft/signalr";

const API = "http://localhost:5080";
const stamp = Date.now().toString().slice(-6);

async function register(i) {
  const username = `party_${stamp}_${i}`;
  const res = await fetch(`${API}/api/auth/register`, {
    method: "POST",
    headers: { "Content-Type": "application/json" },
    body: JSON.stringify({ username, email: `${username}@t.gg`, password: "password123", region: "us-east" }),
  });
  if (!res.ok) throw new Error(`register ${i}: ${res.status}`);
  return res.json();
}

function hub(path, token) {
  return new HubConnectionBuilder()
    .withUrl(API + path, { accessTokenFactory: () => token, transport: HttpTransportType.LongPolling })
    .configureLogging(LogLevel.None)
    .build();
}
const once = (c, e) => new Promise((res) => c.on(e, (a) => res(a)));

async function main() {
  const players = [];
  for (let i = 0; i < 4; i++) players.push(await register(i));
  console.log("Registered 4 players (us-east, 1200 Elo).");

  // Players 0 and 1 form a party.
  const partyLeader = hub("/hubs/party", players[0].token);
  const partyMember = hub("/hubs/party", players[1].token);
  await partyLeader.start();
  await partyMember.start();
  const party = await partyLeader.invoke("CreateParty");
  console.log(`Leader created party ${party.partyId} (code ${party.inviteCode}).`);
  const joined = await partyMember.invoke("JoinParty", { inviteCode: party.inviteCode });
  console.log(`Member joined; party size = ${joined.members.length}.`);

  // Everyone connects to matchmaking; leader queues the party, solos queue themselves.
  const mm = players.map((p) => hub("/hubs/matchmaking", p.token));
  const matchFound = mm.map((c) => once(c, "MatchFound"));
  for (const c of mm) await c.start();

  await mm[0].invoke("JoinQueue", { mode: "ranked" }); // leader -> enqueues party (0 and 1)
  await mm[2].invoke("JoinQueue", { mode: "ranked" }); // solo
  await mm[3].invoke("JoinQueue", { mode: "ranked" }); // solo

  console.log("Queued party + 2 solos; waiting for MatchFound...");
  const matches = await Promise.all(matchFound);
  const lobbyId = matches[0].lobbyId;
  const allSame = matches.every((m) => m.lobbyId === lobbyId);
  const partyIds = new Set([players[0].playerId, players[1].playerId]);
  const lobbyPlayerIds = new Set(matches[0].players.map((p) => p.playerId));
  const partyTogether = [...partyIds].every((id) => lobbyPlayerIds.has(id));

  console.log(`MatchFound -> lobby ${lobbyId}, all-same-lobby=${allSame}, party-together=${partyTogether}`);
  console.log(allSame && partyTogether ? "PASS ✅  party-aware matchmaking works." : "CHECK ⚠️");

  for (const c of mm) await c.stop();
  await partyLeader.stop();
  await partyMember.stop();
}

main().catch((e) => {
  console.error("PARTY TEST FAILED:", e.message);
  process.exit(1);
});
