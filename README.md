# GameLobby — Real-time Matchmaking & Lobby Service

A production-style slice of an **online services backend** — the kind of system that powers
matchmaking, lobbies, player stats and leaderboards in multiplayer games (think Rockstar Online
Services). It demonstrates **Elo-based matchmaking**, **real-time lobbies over WebSockets**,
**player profiles & stats**, **game sessions**, **parties**, and **Redis-cached leaderboards** —
plus the operational concerns a real service needs (metrics, rate limiting, webhooks, tests, CI,
containers).

> **Resume bullet:** *Built a real-time game matchmaking and lobby service using C#/.NET 8, SignalR,
> and Redis, supporting concurrent player sessions, Elo-based + party-aware matchmaking, and
> dynamic global/weekly leaderboards.*

---

## Table of contents

1. [What it does](#1-what-it-does)
2. [Why each technology](#2-why-each-technology)
3. [High-level architecture](#3-high-level-architecture)
4. [Project structure](#4-project-structure)
5. [Data model (SQL) & Redis layout](#5-data-model-sql--redis-layout)
6. [Core workflows (with diagrams)](#6-core-workflows-with-diagrams)
7. [How Elo matchmaking works](#7-how-elo-matchmaking-works)
8. [Feature reference](#8-feature-reference)
9. [API & real-time surface](#9-api--real-time-surface)
10. [Operational concerns](#10-operational-concerns)
11. [Testing strategy](#11-testing-strategy)
12. [Running the project](#12-running-the-project)
13. [Configuration](#13-configuration)
14. [Scaling notes & future work](#14-scaling-notes--future-work)

---

## 1. What it does

A player can:

1. **Register / log in** (JWT-secured).
2. Optionally **create or join a party** to queue with friends.
3. **Queue for matchmaking** — the server groups players of similar **Elo** (skill rating) in the
   same region.
4. Get dropped into a **real-time lobby**: see other players, **chat**, **ready up**; the host can
   **kick** players or **start**, and the lobby **auto-starts** after a countdown when everyone is
   ready.
5. Play a **game session** (simulated here); results are submitted.
6. Results update **stats** (W/L, K/D, playtime), recompute **Elo**, and refresh **global** and
   **weekly leaderboards**.

Everything that needs to feel "live" (queue status, lobby state, chat, match-found, countdown) is
pushed to the browser over **WebSockets** via SignalR — no polling-driven UI.

---

## 2. Why each technology

| Technology | Role in this project | Why it's the right tool |
|---|---|---|
| **C# / .NET 8** | Language + runtime for the whole backend | Statically typed, fast, first-class async; the stack Rockstar's online services use. LTS release. |
| **ASP.NET Core 8** | REST API + hosting + DI + middleware | Mature web framework with built-in dependency injection, auth, rate limiting, health checks. |
| **SignalR** | Real-time messaging (lobbies, queue, chat, party) | Abstracts WebSockets with automatic transport fallback, reconnection, and **per-user targeting** (`Clients.User(id)`). Perfect for lobby/matchmaking events that must be *pushed*, not polled. |
| **SQL Server 2022** | System of record (players, lobbies, sessions, results) | Strong relational integrity, transactions, unique constraints — exactly what you want for accounts, stats and match records. |
| **EF Core 8** | ORM + code-first migrations | Maps C# entities to tables, versioned schema via migrations, LINQ queries instead of hand-written SQL. |
| **Redis** | Hot-path store: matchmaking queues, parties, leaderboards | In-memory, microsecond latency. **Sorted sets** give O(log n) ranked leaderboards "for free"; ideal for high-churn data that doesn't belong in a relational DB. |
| **JWT (Bearer)** | Stateless authentication | No server-side session store; the token carries the player id/claims and works for both REST and the SignalR handshake. |
| **BCrypt** | Password hashing | Adaptive, salted hashing designed to resist brute force — never store plaintext passwords. |
| **React 18 + TypeScript + Vite** | Single-page frontend | Component model for the lobby/queue UI; TypeScript catches API-shape mismatches; Vite gives instant dev reload. |
| **Prometheus (prometheus-net)** | Metrics at `/metrics` | Industry standard for service observability (queue depth, match rate, wait-time histogram). |
| **Docker / Docker Compose** | Reproducible infra + full-stack deploy | One command spins up SQL Server + Redis (+ API + client). No "works on my machine". |
| **xUnit + WebApplicationFactory** | Automated tests | Unit tests for pure logic; in-memory integration tests that boot the real API without external infra. |
| **k6** | Load testing | Scriptable load generator to observe behaviour under concurrent players. |
| **GitHub Actions** | CI | Builds and tests backend + frontend on every push/PR. |

**Design principle:** *SQL Server is the source of truth; Redis is the speed layer.* Durable data
(accounts, match history) lives in SQL; ephemeral/high-frequency data (queues, live parties, ranked
leaderboards) lives in Redis.

---

## 3. High-level architecture

```mermaid
flowchart TB
    subgraph Browser["Browser (React + TypeScript)"]
        UI["Pages: Login, Play, Lobby, Session, Profile, Leaderboard, History"]
        SR["SignalR client"]
    end

    subgraph API["ASP.NET Core 8 API"]
        REST["REST Controllers\nAuth, Players, Lobbies,\nSessions, Matches, Leaderboard"]
        HUBS["SignalR Hubs\nMatchmaking, Lobby, Party"]
        WORK["MatchmakingWorker\n(BackgroundService)"]
        SVC["Services\nLobby, Session, Match,\nMatchmaking, Countdown, Token, Webhook"]
        MET["/metrics, /health, rate limiter"]
    end

    subgraph Data
        SQL[("SQL Server 2022\nEF Core")]
        REDIS[("Redis\nqueues • parties • leaderboards")]
    end

    UI -->|"HTTP (JWT)"| REST
    SR -->|"WebSocket (JWT)"| HUBS
    REST --> SVC
    HUBS --> SVC
    SVC --> SQL
    SVC --> REDIS
    HUBS --> REDIS
    WORK -->|poll & match| REDIS
    WORK -->|create lobby| SQL
    WORK -->|"push MatchFound"| HUBS
```

**Layered solution (Clean-ish architecture):**

```mermaid
flowchart LR
    Domain["GameLobby.Domain\nentities, DTOs, enums,\nEloCalculator, MatchGrouping"]
    Infra["GameLobby.Infrastructure\nEF DbContext, Redis services"]
    Api["GameLobby.Api\ncontrollers, hubs, worker, app services"]
    Domain --> Infra
    Domain --> Api
    Infra --> Api
```

- **Domain** has no external dependencies — pure entities + business rules (Elo math, grouping).
  This is what makes the core logic **unit-testable** without a database or Redis.
- **Infrastructure** implements persistence (EF Core) and Redis access behind interfaces.
- **Api** wires everything together and exposes HTTP + WebSocket endpoints.

---

## 4. Project structure

```
RockstarGame/
├── GameLobby.sln
├── docker-compose.yml              # SQL + Redis (+ API + client under "full" profile)
├── run-api.sh                      # convenience launcher
├── README.md
├── .github/workflows/ci.yml        # CI: backend build+test, frontend build
├── load/queue-load.js              # k6 load script
│
├── src/
│   ├── GameLobby.Domain/           # no I/O — pure model + logic
│   │   ├── Entities/               # Player, PlayerStats, Lobby, LobbyPlayer, GameSession, MatchResult
│   │   ├── Enums/                  # LobbyStatus, SessionStatus
│   │   ├── Dtos/                   # request/response + SignalR payload records
│   │   └── Services/
│   │       ├── EloCalculator.cs    # Elo rating math
│   │       └── MatchGrouping.cs    # pure, testable matchmaking grouping
│   │
│   ├── GameLobby.Infrastructure/
│   │   ├── Data/AppDbContext.cs    # EF Core mappings
│   │   ├── Data/Migrations/        # code-first migrations
│   │   └── Redis/                  # IMatchmakingQueue, ILeaderboardCache, IPartyService (+ Redis impls)
│   │
│   └── GameLobby.Api/
│       ├── Program.cs              # DI, auth, CORS, rate limiting, metrics, hub mapping, DB init
│       ├── Controllers/            # Auth, Players, Lobbies, Sessions, Matches, Leaderboard
│       ├── Hubs/                   # MatchmakingHub, LobbyHub, PartyHub
│       ├── Matchmaking/            # MatchmakingWorker (BackgroundService)
│       ├── Services/               # Lobby/Session/Match/Matchmaking/Countdown/Token/Webhook/Metrics/Seeder
│       └── Configuration/          # JwtOptions, MatchmakingOptions
│
├── tests/GameLobby.Tests/
│   ├── Unit/                       # EloCalculatorTests, MatchGroupingTests
│   └── Integration/                # Api + LobbyHub tests, in-memory Fakes, TestApiFactory
│
└── client/                         # React + Vite + TypeScript
    └── src/
        ├── api.ts                  # typed fetch wrapper
        ├── auth.tsx / party.tsx    # React contexts
        ├── signalr.ts              # hub connection builders
        ├── components/Nav.tsx
        └── pages/                  # Login, Play, Lobby, Session, Profile, Leaderboard, MatchHistory
```

---

## 5. Data model (SQL) & Redis layout

### Relational schema (SQL Server, via EF Core)

```mermaid
erDiagram
    PLAYER ||--|| PLAYERSTATS : has
    PLAYER ||--o{ LOBBYPLAYER : "queues into"
    LOBBY ||--o{ LOBBYPLAYER : contains
    LOBBY ||--o| GAMESESSION : produces
    GAMESESSION ||--o{ MATCHRESULT : records
    PLAYER ||--o{ MATCHRESULT : "scored in"

    PLAYER {
        guid Id PK
        string Username "unique"
        string Email "unique"
        string PasswordHash
        int Elo "default 1200"
        string Region
        string AvatarUrl "nullable"
        datetime CreatedAt
    }
    PLAYERSTATS {
        guid Id PK
        guid PlayerId FK
        int Wins
        int Losses
        int Kills
        int Deaths
        int PlaytimeMinutes
    }
    LOBBY {
        guid Id PK
        string Mode
        string Region
        int Status "Forming/Ready/InGame/Completed/Cancelled"
        int MaxPlayers
        int AverageElo
    }
    LOBBYPLAYER {
        guid Id PK
        guid LobbyId FK
        guid PlayerId
        bool IsReady
        bool IsHost
    }
    GAMESESSION {
        guid Id PK
        guid LobbyId FK
        string JoinCode "unique"
        int Status
        datetime StartedAt
        datetime EndedAt "nullable"
    }
    MATCHRESULT {
        guid Id PK
        guid SessionId FK
        guid PlayerId
        int Kills
        int Deaths
        bool Won
        int EloBefore
        int EloAfter
    }
```

`WinRate`, `K/D` and `GamesPlayed` are **computed properties** (not stored) — derived from the
raw counts to avoid data drift.

### Redis keys

| Key | Type | Purpose |
|---|---|---|
| `mm:pool:{mode}:{region}` | Sorted Set (score = Elo) | Players queueing in a region, sorted by skill |
| `mm:tickets` | Hash | `playerId → ticket JSON` (full queue ticket incl. enqueue time, party id) |
| `mm:pools` | Set | Index of active `mode\|region` pools the worker iterates |
| `lb:elo` | Sorted Set (score = Elo) | **Global** leaderboard |
| `lb:weekly:{year}-W{week}` | Sorted Set (score = points) | **Weekly** leaderboard (key rolls over each ISO week → auto reset) |
| `lb:names` | Hash | `playerId → username` for fast leaderboard rendering |
| `party:{id}` / `party:code:{code}` / `party:member:{playerId}` | String | Party state, invite-code lookup, member→party mapping (all TTL-backed) |

Why **sorted sets** for leaderboards? A ranked top-100 is a single `ZREVRANGE` call, and a player's
rank is `ZREVRANK` — both O(log n). Doing this in SQL would mean an `ORDER BY ... LIMIT` over the
whole table on every request.

---

## 6. Core workflows (with diagrams)

### 6.1 Authentication

```mermaid
sequenceDiagram
    participant C as React
    participant A as AuthController
    participant DB as SQL Server
    C->>A: POST /api/auth/register {username,email,password,region}
    A->>A: BCrypt.HashPassword(password)
    A->>DB: INSERT Player + PlayerStats
    A->>A: TokenService.CreateToken(player)  // signs JWT w/ NameIdentifier=playerId
    A-->>C: { token, playerId, username, elo, region }
    Note over C: token stored in localStorage; sent as Bearer on REST<br/>and via accessTokenFactory on SignalR
```

The JWT contains `NameIdentifier = playerId`. SignalR's default `IUserIdProvider` reads that claim,
which is how the server can push a message to a **specific player** (`Clients.User(playerId)`) even
though it never tracks connection ids manually.

### 6.2 Matchmaking (the heart of the system)

```mermaid
sequenceDiagram
    participant P as Player (React)
    participant H as MatchmakingHub
    participant R as Redis
    participant W as MatchmakingWorker
    participant DB as SQL Server

    P->>H: JoinQueue({mode})  (WebSocket)
    H->>R: ZADD mm:pool:ranked:us-east  (score=Elo)
    H->>R: HSET mm:tickets  playerId→ticket
    H-->>P: QueueStatus {position, playersInQueue}

    loop every ~1.5s (BackgroundService)
        W->>R: read active pools + tickets
        W->>W: MatchGrouping.FormGroups(...)  // Elo window, widens w/ wait, parties intact
        alt a full group is found
            W->>R: ZREM/HDEL the matched players (atomic claim)
            W->>DB: INSERT Lobby + LobbyPlayers
            W->>H: push "MatchFound" to each player (Clients.User)
            H-->>P: MatchFound {lobbyId, players, avgElo}
        end
        W->>R: timeout players waiting > 120s → push "MatchmakingTimeout"
        W->>W: update Prometheus metrics + optional webhook
    end

    P->>P: navigate to /lobby/{lobbyId}
```

### 6.3 Lobby lifecycle

```mermaid
stateDiagram-v2
    [*] --> Forming: worker creates lobby
    Forming --> Ready: all players ready (starts 30s countdown)
    Ready --> Forming: someone unreadies (cancels countdown)
    Ready --> InGame: host starts OR countdown elapses
    Forming --> InGame: host starts (if all ready)
    InGame --> Completed: results submitted
    Forming --> Cancelled: everyone leaves
```

```mermaid
sequenceDiagram
    participant A as Player A (host)
    participant B as Player B
    participant L as LobbyHub
    participant CD as LobbyCountdownService
    participant DB as SQL Server

    A->>L: JoinLobby(id)
    B->>L: JoinLobby(id)
    L-->>A: LobbyState
    L-->>B: LobbyState
    B->>L: SendMessage(id,"gg")  --> ReceiveMessage broadcast
    A->>L: SetReady(true)
    B->>L: SetReady(true)
    L->>CD: all ready → Start(id)
    CD-->>A: CountdownStarted(30s)
    CD-->>B: CountdownStarted(30s)
    Note over CD: after 30s (or host StartGame)
    CD->>DB: create GameSession (join code)
    CD-->>A: GameStarting(session)
    CD-->>B: GameStarting(session)
```

The host can also `KickPlayer(id, target)` → the target receives a `Kicked` event and is removed;
host is auto-promoted if the current host leaves.

### 6.4 Session results → stats → Elo → leaderboards

```mermaid
sequenceDiagram
    participant C as React (Session page)
    participant M as MatchesController
    participant S as MatchService
    participant DB as SQL Server
    participant R as Redis

    C->>M: POST /api/matches/result {sessionId, [{playerId,kills,deaths,won}]}
    M->>S: SubmitAsync(request)
    S->>S: snapshot each player's Elo (for fair opponent average)
    loop each player
        S->>S: newElo = Elo + K*(actual - expected vs opponent avg)
        S->>DB: update PlayerStats (W/L,K/D,playtime), Player.Elo, insert MatchResult(eloBefore,eloAfter)
    end
    S->>DB: mark Session Completed, Lobby Completed
    S->>R: ZADD lb:elo (new Elo)  +  ZINCRBY lb:weekly (Elo delta)
    S-->>C: updated player profiles
```

### 6.5 Party flow

```mermaid
sequenceDiagram
    participant L as Leader
    participant M as Member
    participant PH as PartyHub
    participant Q as MatchmakingHub
    participant R as Redis

    L->>PH: CreateParty()  → invite code
    M->>PH: JoinParty({inviteCode})
    PH-->>L: PartyState (broadcast to all members)
    PH-->>M: PartyState
    L->>Q: JoinQueue()  // only leader can
    Q->>R: enqueue ALL party members with same PartyId
    Note over R: MatchGrouping keeps the party together (never split across lobbies)
```

---

## 7. How Elo matchmaking works

### The rating math (`EloCalculator`)

For a player rated `R` facing an opponent (or opponent **average**) rated `Ro`:

- **Expected score:** `E = 1 / (1 + 10^((Ro − R) / 400))`
- **New rating:** `R' = R + K · (S − E)` where `S = 1` for a win, `0` for a loss, and `K = 32`.

Consequences (all covered by unit tests):

- Beating a **higher-rated** field gains more than beating a weaker one.
- For equal ratings it's **zero-sum**: winner `+16`, loser `−16`.
- Ratings never go negative.

### The grouping algorithm (`MatchGrouping`, pure & unit-tested)

```mermaid
flowchart TD
    A["Tickets in a pool<br/>(sorted by Elo)"] --> B["Build units<br/>parties = 1 unit, solos = 1 unit each"]
    B --> C["Drop oversized parties<br/>(> match size)"]
    C --> D["Greedy: pack consecutive units<br/>until exactly N players"]
    D --> E{"Elo spread ≤ allowed range?"}
    E -- yes --> F["Form match → remove units → repeat"]
    E -- no --> G["Advance anchor by one unit"]
    G --> D
```

The **allowed Elo range widens with wait time**, which gives long-waiting players priority and
guarantees they eventually match:

```
allowedRange = clamp(BaseEloRange + EloRangeGrowthPerSecond × waitSeconds, BaseEloRange, MaxEloRange)
             = clamp(50 + 20 × waitSeconds, 50, 400)     // defaults
```

So a 300-Elo spread won't match instantly (range starts at 50) but **will** match after ~13s of
waiting. Parties always stay in the same match because they're treated as an indivisible unit.

---

## 8. Feature reference

### Player system
- Register (BCrypt-hashed password) + login → JWT.
- Profile with full stats; **update display name + avatar** (`PUT`, self only).
- Dedicated **stats** endpoint and **match history** endpoint.

### Matchmaking
- Join / leave queue over WebSocket.
- **Elo-based** grouping with **widening search** (priority to waiters).
- Configurable **match size** (2/4/6/8…).
- **Region-aware** (only matches within the same region pool).
- **Party-aware** (parties matched together).
- **Timeout** after 2 minutes with a client notification, then auto-dequeue.

### Lobbies (real-time)
- Auto-created on match; live **player list** + ready state.
- **Chat**, **host kick**, host **start**, **30s auto-start countdown**, leave/disband, host promotion.

### Sessions & stats
- Session created on start with a unique **join code**; status tracked `Created→InProgress→Completed`.
- Result submission updates **W/L, K/D, playtime**, recomputes **Elo**, stores a `MatchResult` audit row.

### Leaderboards
- **Global** (Elo) and **weekly** (Elo points gained this ISO week, auto-resetting) — both Redis sorted sets.
- Player rank lookup.

### Operational
- **Rate limiting** (100 req/min per user/IP), **Prometheus `/metrics`**, **match webhook**,
  **graceful shutdown**, **health check**, **demo data seeding**.

---

## 9. API & real-time surface

### REST endpoints

| Method | Route | Description |
|---|---|---|
| POST | `/api/auth/register` | Create account, returns JWT |
| POST | `/api/auth/login` | Login, returns JWT |
| GET | `/api/players/me` | Current profile + stats |
| GET | `/api/players/{id}` | Public profile |
| PUT | `/api/players/{id}` | Update display name / avatar (self only) |
| GET | `/api/players/{id}/stats` | Player stats |
| GET | `/api/players/{id}/matches` | Match history |
| GET | `/api/lobbies/{id}` | Lobby state |
| GET | `/api/sessions/{id}` · `/by-code/{code}` | Session info |
| POST | `/api/matches/result` | Submit scoreboard → stats/Elo/leaderboards |
| GET | `/api/leaderboard?count=100` | Global top players |
| GET | `/api/leaderboard/weekly?count=100` | Weekly board |
| GET | `/metrics` · `/health` | Observability |

### SignalR hubs & events

| Hub | Client → server | Server → client events |
|---|---|---|
| `/hubs/matchmaking` | `JoinQueue`, `LeaveQueue`, `GetStatus` | `MatchFound`, `MatchmakingTimeout` |
| `/hubs/lobby` | `JoinLobby`, `SetReady`, `SendMessage`, `KickPlayer`, `StartGame`, `LeaveLobby` | `LobbyState`, `ReceiveMessage`, `CountdownStarted`, `CountdownCancelled`, `GameStarting`, `Kicked`, `PlayerLeft` |
| `/hubs/party` | `CreateParty`, `JoinParty`, `LeaveParty`, `GetParty` | `PartyState`, `PartyDisbanded` |

---

## 10. Operational concerns

- **Rate limiting** — ASP.NET Core fixed-window limiter, partitioned by player id (or IP for
  anonymous), applied to REST controllers only (not the WebSocket hubs). Limit is configurable.
- **Metrics** (`/metrics`) — custom gauges/counters: `gamelobby_queue_players`,
  `gamelobby_matches_formed_total`, `gamelobby_players_matched_total`, `gamelobby_queue_timeouts_total`,
  and a `gamelobby_match_wait_seconds` histogram, plus default HTTP metrics.
- **Webhook** — if `Matchmaking:MatchWebhookUrl` is set, every formed match POSTs a JSON payload to
  that URL (fire-and-forget, 5s timeout) — useful for integrating external systems.
- **Graceful shutdown** — the worker observes the host cancellation token, finishes its tick, and
  stops cleanly; in-flight lobbies/sessions are already persisted in SQL.
- **Health** (`/health`) — readiness probe for orchestration.
- **Seeding** — on first run, 18 demo players are created (login: any seeded name / `password123`)
  and the leaderboard is hydrated.

---

## 11. Testing strategy

```mermaid
flowchart LR
    U["Unit tests\nEloCalculator, MatchGrouping\n(pure, no infra)"]
    I["Integration tests\nWebApplicationFactory\nEF InMemory + fake Redis"]
    S["SignalR tests\nreal hub over test server\nready broadcast + chat"]
    L["Load test\nk6 ramp to ~100 VUs"]
    U --> CI
    I --> CI
    S --> CI
    CI["GitHub Actions"]
```

- **Unit** (`tests/.../Unit`) — Elo math (expected score, K-factor, zero-sum, bucketing) and the
  grouping algorithm (full match, not-enough-players, widening, party-stays-together, oversized party).
- **Integration** (`tests/.../Integration`) — boots the **real API** in-memory via
  `WebApplicationFactory`, swapping SQL Server for **EF InMemory** and Redis for **in-memory fakes**,
  so tests need **zero external infra**. Covers register/login, profile update, full match-result
  pipeline (Elo + stats + history + leaderboard), and rate limiting (isolated factory).
- **SignalR** — connects two real hub clients through the test server and asserts that `SetReady`
  and `SendMessage` broadcast to other lobby members.
- **End-to-end (live)** — `client/e2e-test.mjs` drives the full queue→lobby→session→results loop;
  `client/party-test.mjs` proves party-aware matchmaking.
- **Load** — `load/queue-load.js` (k6) ramps to ~100 concurrent virtual players.

```bash
dotnet test                 # 25 tests
node client/e2e-test.mjs    # live full loop (API must be running)
node client/party-test.mjs  # live party flow
k6 run load/queue-load.js   # load (install k6 first)
```

---

## 12. Running the project

### Prerequisites
.NET 8 SDK · Docker · Node 18+

### Local dev (recommended while coding)

```bash
# 1) Infra
docker compose up -d                 # SQL Server + Redis

# 2) API (migrates DB + seeds demo players on first run)
./run-api.sh                         # or: dotnet run --project src/GameLobby.Api
#    → http://localhost:5080  (Swagger at /swagger)

# 3) Client
cd client && npm install && npm run dev
#    → http://localhost:5173
```

The Vite dev server proxies `/api` and `/hubs` to the API, so there are no CORS issues in dev.

### Full stack in containers

```bash
docker compose --profile full up --build
#   client → http://localhost:3000   (nginx serves the SPA and proxies to the API)
#   api    → http://localhost:5080
```

### Try the full loop
Log in as `Maverick` / `password123`, click **Find Match**, then open a second
browser/incognito window, log in as another seeded player of similar Elo, and queue too. You'll be
matched into a shared lobby. (Default match size is 4 — set `Matchmaking:PlayersPerMatch` to `2`
for quick two-window testing.)

---

## 13. Configuration

`src/GameLobby.Api/appsettings.json` (override via environment variables, e.g.
`ConnectionStrings__Redis`):

| Key | Default | Meaning |
|---|---|---|
| `ConnectionStrings:SqlServer` | localhost,1433 | SQL Server connection |
| `ConnectionStrings:Redis` | localhost:6379 | Redis connection |
| `Jwt:Key` / `Issuer` / `Audience` / `ExpiryMinutes` | dev defaults | Token signing (change the key outside dev) |
| `Matchmaking:PlayersPerMatch` | 4 | Players per match |
| `Matchmaking:TickIntervalMs` | 1500 | Worker poll interval |
| `Matchmaking:BaseEloRange` / `EloRangeGrowthPerSecond` / `MaxEloRange` | 50 / 20 / 400 | Widening-search tuning |
| `Matchmaking:QueueTimeoutSeconds` | 120 | Auto-dequeue + notify |
| `Matchmaking:LobbyCountdownSeconds` | 30 | Auto-start countdown |
| `Matchmaking:MatchWebhookUrl` | "" | Optional webhook target |
| `Matchmaking:SeedDemoPlayers` | true | Seed demo data on first run |
| `RateLimiting:PermitLimit` | 100 | Requests/min per user-IP |

---

## 14. Scaling notes & future work

- **Distributed matchmaking** — the worker runs in-process for simplicity. To scale horizontally,
  extract it into a dedicated worker service and add the **SignalR Redis backplane** so multiple API
  instances share connection state. The queue/leaderboard are already in Redis, so the data layer is
  ready for it.
- **Server-authoritative results** — match results are client-reported here to demonstrate the
  stats pipeline; a real game server would report them.
- **Possible extensions** — friend lists, seasonal Elo resets, role/team assignment, anti-abuse on
  result submission, and OpenTelemetry tracing.
```
