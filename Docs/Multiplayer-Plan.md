# Multikill — Online Multiplayer Planning Doc

Status: **Direction / not yet started.** The project is currently single-player only
(local player + AI bots, built at runtime by `Bootstrap.cs`). This doc captures the
agreed direction for adding online multiplayer so nothing is lost before the work begins.

Target platform: **Steam** (standalone build, possibly with its own launcher).
Target mode online: round-based arena FPS with **lobbies + matchmaking**.

---

## 1. Guiding principles

1. **Server-authoritative from day one.** The server (whoever runs it) is the referee
   for all gameplay state — movement results, damage, kills, health, round outcome.
   Clients send *input*, never authoritative state. This is the one thing we must not
   skip, because it keeps later choices (host vs. dedicated) cheap to change.
2. **Swappable transport.** Build netcode against a plain local/IP transport
   (Unity Transport over localhost) for development, and swap in the **Steam transport**
   for release. ~90% of multiplayer work is then testable without Steam running.
3. **Steam-relay-first, dedicated servers later.** Ship with a host/listen-server model
   over Steam's relay (free, no infra). Dedicated servers are an optional *later* upgrade
   for competitive/ranked/scale — and because we're server-authoritative, that becomes a
   *deployment* change (headless build), not a rewrite.
4. **Keep lobby state and game state separate.** Lobby = lightweight, persists across
   rounds (names, ready flags, settings). Game session = heavy, torn down/rebuilt each
   round (positions, health, combat). Conflating them makes "return to lobby between
   rounds" painful.

---

## 2. Architecture overview

Three distinct layers (built separately, in this order):

| Layer | Job | Maps to |
|---|---|---|
| **Matchmaking** | Find/create a suitable game when a player clicks Play | New `MatchmakingManager` + Steam/UGS backend |
| **Lobby** | Pre-game room: gather, pick class, ready up, launch round | New `LobbyManager` above `RoundManager`; reuse `ClassSelectUI` |
| **Game session** | The server-authoritative networked round | Refactor of existing combat + `RoundManager` |

Player flow: **click Play → matchmaker finds/creates lobby → players fill lobby & ready
→ lobby starts session → round plays (server-authoritative) → back to lobby / rematch.**

### Topology
- **Launch:** listen server (a player's machine is also the server) over Steam relay.
- **Later (optional):** dedicated headless servers for competitive/ranked.
- Same server code runs in both cases (NGO host build vs. dedicated server build).

---

## 3. Netcode stack (to decide)

- **Recommended (Steam-first):** **Netcode for GameObjects (NGO)** — integrates with the
  existing `MonoBehaviour`/`GameObject`/`Bootstrap` design. Transport: Unity Transport for
  dev, Steam transport (SDR relay) for release.
- **Lobby/matchmaking backend options:**
  - **Steamworks** (Steam Matchmaking + Lobbies API, relay via SDR, friends/invites,
    auth). Free. Steam-only. **Recommended given Steam-only target.**
  - **Unity Gaming Services (UGS)** — Lobby + Matchmaker + Relay + Authentication.
    Platform-agnostic / crossplay-friendly, usage-based pricing. Keep as fallback if a
    non-Steam launcher path or crossplay is wanted later.

---

## 4. Concrete code changes (Multikill-specific)

Existing structure is well-decoupled (`Combatant` / `Health` / `CombatDirector` /
`RoundManager`), which makes the retrofit tractable. Required changes:

1. **Networked objects:** make `Player`, bots, `Health`, `Combatant`, weapons
   server-spawned networked objects — not locally instantiated by `Bootstrap`.
2. **Server-authoritative combat:** move ALL damage/kill/headshot decisions in
   `CombatDirector` to run **server-side only**. (Currently the local client decides hits
   instantly — trivially cheatable online.)
3. **Connection flow:** convert `Bootstrap`'s "build everything on Play" into host/client
   connection flow — the server builds the arena and spawns players as they join.
4. **Client prediction + reconciliation** in `PlayerController` movement (responsive local
   movement, corrected against server).
5. **Interpolation** for remote players; **lag compensation (rewind)** for hitscan — the
   latter is essential for a hitscan shooter and is one of the harder pieces.
6. **Events → RPCs:** `AnnouncerUI`, `Tracer`, `LeaderOutline`, streak tags, gunshot/FX.
7. **Sync systems:** `RoundManager`, `StatsSystem`, scoreboard as networked state.
   `RoundManager` runs server-authoritative and reports "round over" up to the lobby.

---

## 5. Lobbies & matchmaking

- **Lobby:** networked room with owner + settings (map, mode, round count, max players).
  Players join/leave, see names, pick class (`ClassSelectUI` becomes the ready screen),
  toggle ready. Starts the session when enough are ready or a countdown expires. After a
  round, players return here for next round / rematch vote — this is where "join for
  rounds" lives.
- **Matchmaking ("search"):**
  - **Quick match** — slot into an open lobby or create one and wait.
  - **Lobby browser** — filterable list (mode, region, ping) for manual join. Cheap; ship
    this too.
  - Launch criteria: region + mode + open slots. **Skill-based matchmaking (SBMM) is a
    later addition** once a rank system exists.

---

## 6. Testing strategy

Most development is testable **locally on one machine, without Steam.**

1. **Daily loop:** Unity **Multiplayer Play Mode** (up to 4 virtual players in-editor) or
   **ParrelSync**; host + clients over `127.0.0.1` with Unity Transport.
2. **Correctness:** turn on the **network simulator** (latency ~80–150 ms + 2–5% packet
   loss) — this reveals missing interpolation/prediction/lag-comp that localhost hides.
   Do this early and often; a shooter that only works on localhost is not working.
3. **Pre-milestone:** standalone builds, launch multiple `.exe`s, still local.
4. **Real network:** two+ machines on different networks (e.g. PC + laptop on hotspot).
5. **Steam layer (last):** swap to Steam transport + **App ID 480 (Spacewar)** for dev
   (no own App ID needed yet); test lobbies/matchmaking/relay. Then real App ID pre-launch.

**Steam testing gotchas:**
- Steam must be running + logged in; `steam_appid.txt` next to the build sets the app.
- **One Steam account per machine at a time** → testing *real* Steam lobbies with 2 players
  needs **two machines / two accounts**. This only applies to validating the Steam layer;
  day-to-day netcode work stays on localhost.

### 6a. Remote / overseas testing (distributed dev team)

Fully possible throughout development, including with coworkers on other continents.
Real overseas latency (150–300 ms) is valuable — it exercises prediction / interpolation /
lag-compensation in a way the local simulator only approximates.

**Before Steam is wired up** (netcode still on IP/Unity Transport):
- **Virtual LAN (recommended):** Tailscale / ZeroTier / Hamachi — a mesh VPN that puts all
  teammates on one private network with stable IPs. No port forwarding, no code changes;
  connect by the virtual IP as if on a LAN. Works worldwide, free tiers cover a small team.
  Best path of least resistance for a distributed dev team.
- **Direct IP + port forwarding:** host forwards the game's UDP port and shares their public
  IP. Free but fiddly (router/firewall) and exposes the host IP. Fine for a one-off.
- **Relay service (UGS Relay):** closest to the shipped connection path; more setup than a VPN.

**Once the Steam transport is in:** test the real shipping path — Steam relay (SDR) handles
overseas routing + NAT automatically. Each coworker needs their **own Steam account on their
own machine**, running a build with **App ID 480**. Validates real relay/region behavior.

**Caveats:**
- **Separate "distance" from "bugs":** some roughness at 250 ms is just the speed of light,
  not a defect. Compare against the local simulator at matched latency to tell them apart.
  (At ship time, matchmaking's region matching is what avoids these pings in practice.)
- Keep the **local one-machine loop (Multiplayer Play Mode + simulator) as the primary daily
  workflow** — faster, catches most bugs. Use overseas sessions as periodic reality checks
  on latency and the relay layer.

---

## 7. Recommended build order

1. **Server-authoritative session** (the combat + spawning refactor). Nothing else matters
   until a networked round works. Test on localhost + simulator. ✅ done (Phase 1/1b).
2. **Lobby layer** — `LobbyManager` that owns pre-game state and launches the session; wire
   `ClassSelectUI` in as the ready screen.
   - ✅ **Matchmaking queue + bot lobby-fill** landed (on Unity Transport): `RoundManager`
     has a `Matchmaking` state that waits `QueueDeadline` then backfills bots to
     `MatchSize` (fill-once); `ConnectUI` shows the queue panel. This is the queue +
     roster-fill half of the lobby; a full `LobbyManager` (ready-up, map/mode settings,
     return-to-lobby) is still to come.
3. **Matchmaking** — the Play button (quick match + lobby browser). SBMM only after ranks.
   The local queue/deadline/fill logic is transport-agnostic and slots behind a Steam
   matchmaker unchanged.
4. **Steam integration** — swap transport to Steam, lobbies via Steamworks, App ID 480 then
   real App ID.
5. **(Optional, later)** dedicated headless servers for competitive/ranked.

---

## 8. Open decisions

- [ ] Confirm netcode stack: NGO + Steam transport (recommended) vs. alternative.
- [ ] Confirm backend: Steamworks lobbies (recommended, Steam-only) vs. UGS (portable).
- [ ] Max players per lobby / round count / mode settings.
- [ ] Whether a non-Steam standalone/launcher path is ever needed (affects Steam-only lock-in).
- [ ] Rank system design (gates SBMM and any future dedicated-server competitive mode).

_Estimated effort: weeks, not an afternoon — the server-authority refactor touches nearly
every gameplay script, but the codebase's decoupling makes it tractable._
