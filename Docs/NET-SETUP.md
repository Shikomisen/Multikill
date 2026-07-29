# Multikill — Phase 1 Online PVP: Editor Setup & Test Guide

The Phase 1 netcode (server-authoritative combat + host/join + self-test) is
**written in code** (`Assets/Scripts/Net/` + the converted gameplay scripts).
Because a few things can only be created in the Unity Editor, do the one-time
setup below, then use the test loop. See `Docs/Multiplayer-Plan.md` for the
overall direction and `Assets/Scripts/Net/` for the code.

> Movement model for this slice is **owner-authoritative** (players move
> themselves, replicated via `ClientNetworkTransform`); **combat is fully
> server-authoritative**. Client prediction/reconciliation + hitscan lag
> compensation are Phase 1b. (Replay is now re-enabled online — see §D.)

---

## A. One-time editor setup

### 1. Self-test tool — use SEPARATE processes (not MPPM)
> ⚠️ **Do not use Multiplayer Play Mode (MPPM) for this project.** MPPM virtual
> players share one process and **share all static/singleton state**. This game
> is singleton-heavy (`Combatant.All`, `*.Instance`, `NetBootstrap.initialized`),
> so a second virtual player skips its own build (the shared `initialized` flag is
> already true) → **blank black screen**, and forcing past it makes the two players
> clobber each other's singletons. Test with separate processes instead — which is
> also how it runs for real (separate machines).

Pick one:
- **Editor + standalone build (quickest):** File → Build Settings → Build. Run the
  `.exe` and click **HOST**, then in the **Editor** press Play and **JOIN**
  `127.0.0.1`. (Or run two `.exe`s.) No extra packages.
- **ParrelSync (nicer iteration):** add ParrelSync (GitHub, or a package), then
  Clones Manager → *Create new clone*. Open the clone — it's a **separate** editor
  process with isolated statics. One instance HOSTs, the other JOINs `127.0.0.1`.

### 2. NetworkManager (in `Assets/Scenes/SampleScene.unity`)
- Create an empty GameObject named **`NetworkManager`**.
- Add components: **NetworkManager** + **Unity Transport** (`UnityTransport`).
- On NetworkManager, set **Network Transport** = the UnityTransport you added.
- Leave protocol = Unity Transport, default port is set from code (7777).

### 3. Player prefab — `Assets/Prefabs/NetPlayer.prefab`
Create an **empty GameObject**, add these components, then drag it into
`Assets/Prefabs/` to make a prefab and delete it from the scene:
- **NetworkObject**
- **ClientNetworkTransform**  ← our owner-authoritative subclass (NOT plain NetworkTransform)
- **Combatant**
- **Health**
- **NetworkPlayer**

Do **not** add a CharacterController or any visuals — `NetworkPlayer` builds the
body (and the owner's camera/input) at runtime via `Bootstrap.BuildBodyVisuals`.

### 4. Bot prefab — `Assets/Prefabs/NetBot.prefab`
Same idea, but:
- **NetworkObject**
- **NetworkTransform**  ← the STOCK one (bots are server-authoritative)
- **Combatant**
- **Health**
- **NetworkBot**

### 5. Register prefabs (NGO 2.x — via a Network Prefabs List, not an inline list)
In NGO 2.x the NetworkManager no longer has a drag-in prefab list; prefabs are
registered through a **Network Prefabs List** ScriptableObject. Both NetPlayer and
NetBot must have a **NetworkObject** or they won't be registerable.

Easiest (auto):
- **Edit → Project Settings → Netcode for GameObjects** → enable **Generate Default
  Network Prefabs List** (create the `DefaultNetworkPrefabs.asset` if prompted).
- Every prefab with a NetworkObject is then auto-added — NetPlayer/NetBot register
  automatically, nothing to drag.

Manual (explicit):
- Project window → **right-click → Create → Netcode → Network Prefabs List**.
- Select it → **+** twice → assign **NetPlayer** and **NetBot**.
- NetworkManager → **NetworkConfig → Network Prefabs Lists** → **+** → assign that list.

Then set the player prefab (separate single field):
- NetworkManager → **NetworkConfig → Player Prefab** = **NetPlayer**.
  (NGO auto-spawns this for every connected client.)

### 6. NetGame object (the round authority) in `SampleScene`
- Create an empty GameObject named **`NetGame`**.
- Add components: **NetworkObject** + **RoundManager**.
- On RoundManager, set **Bot Prefab** = the **NetBot** prefab.
- This in-scene NetworkObject holds the server-authoritative round state.

### 6b. Add the scene to Build Settings
NGO will warn that the current scene isn't in the build list (scene management is
on by default). Click **"Add it now"** (or File → Build Settings → **Add Open
Scenes**). Required so clients / MPPM virtual players can sync to `SampleScene`.
*(Alternative: NetworkManager → NetworkConfig → Enable Scene Management = off — a
single runtime-built scene doesn't strictly need it.)*

### 7. Matchmaking / bots
Bots now **fill the lobby** rather than being a fixed count. When the server starts it
enters a **matchmaking queue** (state `Matchmaking`): it waits up to
`GameConfig.QueueDeadline` (30s) for humans to join, ending early if the lobby reaches
`GameConfig.MatchSize` (8). At the deadline it backfills every empty slot with bots so
the match always starts with `MatchSize` combatants (fill-once — later joiners just add
to the roster). Knobs in `Assets/Scripts/Config/GameConfig.cs`:
- `MatchSize` (8) — target combatants per lobby (humans + bots).
- `QueueDeadline` (30s) — how long the queue waits before filling.
- `FillWithBots` (true) — set **false** for pure-human PVP (no backfill).

For quick solo testing, just HOST: after the 30s queue you'll get 1 human + 7 bots.
(Lower `QueueDeadline` to skip the wait; `RoundTime` is 300s — drop it to ~60s while
testing.)

That's it — no asmdefs needed (NGO compiles into Assembly-CSharp).

---

## B. Test loop

> **Builds & pink materials:** the game builds every material at runtime via
> `Shader.Find`/`CreatePrimitive`, so Unity's build shader-stripping removes them
> and everything renders **pink** in a build. Fixed by adding `Standard`,
> `GUI/Text Shader`, and `Multikill/LeaderOutline` to **Project Settings → Graphics
> → Always Included Shaders** (already done in `GraphicsSettings.asset`). If you
> add a new runtime shader later, add it there too, and **rebuild** after changes.

### Smoke test (single editor)
Press **Play** → the start menu appears → click **HOST**. Confirm the **matchmaking
queue** appears (`1 / 8 players`, 30s countdown); at the deadline it reports filling 7
slots and **7 bots spawn**. Then confirm: arena builds, your player spawns with a
camera, WASD/mouse move + look, LMB shoots, bots take damage and die, respawns happen,
HUD/scoreboard (TAB) update. (Lower `GameConfig.QueueDeadline` to skip the wait.)

### Two players (separate processes — see §A.1)
1. Start instance #1 (the `.exe`, or a ParrelSync clone) → click **HOST**.
2. Start instance #2 (the Editor, or the other clone) → **JOIN** `127.0.0.1`.
3. Verify:
   - Both instances show the **queue** counting `2 / 8`; at the deadline **6 bots**
     fill and both see the same roster + `MATCH STARTING` callout.
   - Both players see each other move (name tags on opponents).
   - **A shot from one client damages/kills the other, decided server-side**
     (health syncs; no local-only kills; spawn protection works).
   - Round timer + state (MATCHMAKING/INTERMISSION/ACTIVE) match on both.
   - Class select (B / intermission) applies on next spawn for the right player.

> Tip: join the 2nd instance **before** the host's 30s deadline to see live backfill
> (queue shows `2 / 8`, 6 bots). Join after and you simply add to the roster (fill is
> one-shot at the deadline).

> If instance #2 shows a **blank black screen**, you're on MPPM virtual players —
> switch to a build or ParrelSync clone (§A.1). Separate processes fix it.

### Latency reality check (optional, do early)
On the NetworkManager's UnityTransport, enable **Network Simulator** (~120 ms
latency, 2–5% loss). Remote players will rubber-band — that's the movement work
the server-authoritative movement rewrite (next increment) will fix. Combat
should still resolve correctly on the server.

### Lag compensation (Phase 1b — already in code, no setup)
`LagCompensation` is auto-added by `NetBootstrap` and runs on the server only.
With the simulator on (~120 ms), fire at a *moving* remote player: hits should
register where you saw them, not lag behind. If shots consistently land slightly
**ahead of / behind** a strafing target, tune `GameConfig.LagCompInterpDelay`
(start 0.1 s; raise if you must lead less, lower if you're over-leading) to match
the NetworkTransform interpolation delay.

---

## C. Remote testing with other devs (task 4)

Before the Steam transport exists, put everyone on one virtual LAN and connect by
the virtual IP as if local — no port forwarding, no code changes:
- Install **Tailscale** (recommended) or ZeroTier/Hamachi on each machine.
- Host clicks **HOST**; others **JOIN** using the host's Tailscale IP (port 7777).
- Real overseas latency (150–300 ms) is a useful stress test for Phase 1b.

(Once the Steam transport lands in a later phase, testing switches to Steam's
relay with per-dev Steam accounts + App ID 480 — see `Multiplayer-Plan.md` §6a.)

---

## D. Known limitations / things to watch (Phase 1 scope)

- **Hit registration** is now **lag-compensated** (server rewind — Phase 1b). ✅
- **Movement** is still owner-authoritative (interim). Rubber-banding under
  latency is expected until the **server-authoritative movement rewrite** (the
  next increment: server-auth + client prediction + reconciliation). This is
  required for the dedicated-server model.
- **Remote-player CharacterController:** we keep the CC enabled on all peers so
  the server has a torso hitbox for everyone. If remote bodies visibly jitter,
  the fix is to disable the CC on non-authority peers and add a trigger capsule
  hitbox — noted as a follow-up.
- **Health-pack availability** is server-authoritative for healing and synced by
  index on pickup; brief visual flicker under heavy latency is possible.
- **Replay** is re-enabled online: server records the round, and at round end the
  best-multikill **first-person POV** highlight is streamed to all clients and played
  in a synced, **unskippable** `Replay` phase (speed-ramped, slow-mo on kills). Skipped
  when no one exceeds a 1-kill streak. See `Assets/Scripts/Replay/`.
- **Matchmaking queue + bot lobby-fill** is built on Unity Transport (local/LAN):
  queue deadline → backfill to `MatchSize` with bots (fill-once). See §A.7.
- Not yet built (later phases): **Steamworks matchmaking/lobby browser**,
  **Steam transport/relay**, dedicated-server start mode, mid-match bot rebalancing.
