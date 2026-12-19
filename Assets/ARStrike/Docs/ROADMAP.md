# AR STRIKE development roadmap

## Phase 0 — Repository foundation
- [x] Unity 6 project structure and package manifest.
- [x] Pin NGO 3.3.1 and Unity Transport 6.7.0 for Unity 6000.7.
- [x] 2–8 player rules, two free and three premium weapon slots.
- [x] One-hit vest component.
- [x] Offline greybox practice-scene generator and repository validation.

## Phase 1 — Offline gameplay prototype source
- [x] First-person CharacterController movement and camera aim.
- [x] Touch joystick, drag-look, fire, reload, crouch and jump source.
- [x] Finite ammo, fire cadence, hitscan range, movement spread and reload timing.
- [x] Free Rifle A: three 60-round magazines (180 rounds at match start).
- [x] Five distinct fictional weapon balance profiles with paid sidegrade DPS checks.
- [x] Respawning practice targets and generated greybox arena source.
- [ ] Unity Editor compilation and actual Android device play-test.
- [ ] Tune touch sensitivity, performance and HUD layout on multiple screen sizes.

## Phase 2 — Core Breach match loop
- [x] Define 1v1 through 4v4 team format, best-of-9, side swap and round timing.
- [x] Deterministic Core activation, interruption, disarm, detonation and win-condition state machines.
- [x] C# match state for round phases, scores, team sides, timeout and elimination.
- [x] Server source validates Core Site A/B position and plant/disarm interaction conditions.
- [x] Server match-controller source assigns teams, spawns, Core carrier and resolves round outcomes.
- [ ] Generate the multiplayer scene in Unity and validate in Editor.
- [ ] Test plant/disarm interactions, interruptions, round reset and spectators in Unity.

## Phase 3 — Network multiplayer prototype
- [x] Server-authoritative NGO player source for input, movement, firing cadence, hitscan, health, ammo and vest.
- [x] NetworkVariables for team, health, weapon, ammo, vest, Core carrier, alive state and match/objective state.
- [x] Capacity-based connection approval (2–8) and local direct-UDP Host/Server/Client bootstrap source.
- [x] Network mobile HUD source and Editor generator for player prefab and test arena.
- [ ] Unity Editor compilation of all NGO/UTP scripts and generated prefab/scene.
- [ ] Connect two separate instances and test 1v1, then 2v2 and 4v4.
- [ ] Configure production dedicated-server hosting or Unity Relay and public reachability.
- [x] Add Unity Authentication anonymous sign-in and Worker-side RS256 identity JWT verification against Unity JWKS, including project-scoped player validation.
- [ ] Add client prediction/reconciliation, reconnect, server migration policy, latency and packet-loss simulation.
- [x] Add Cloudflare 2–8 player queue and per-match Durable Object rooms with short-lived, opaque, single-use join tickets.
- [x] Add per-match server assignment leases, heartbeat health checks, stale-server takeover, token fencing, and lease-protected ticket consumption / match closure.
- [x] Add provider-neutral Docker fleet-manager source, bounded capacity / UDP port allocation, and automated Node tests.
- [ ] Configure UNITY_PROJECT_ID and both Cloudflare service secrets, deploy the latest Worker source, and verify live health, authorization, ticket, takeover and match-closure paths.
- [ ] Security review, rate limiting, anti-cheat and load testing.

## Phase 4 — Inventory and Android release
- [ ] Connect verified purchase entitlements for three premium weapons and armor vest.
- [ ] Define transparent prices and restore-purchase handling.
- [ ] Configure Android package identity, signing, icons, orientation and privacy disclosures.
- [ ] Produce signed Android build and verify installation/update behavior.
- [ ] Device QA, crash reporting and store submission.

## Release gate

A feature is not complete until it passes its relevant automated checks and, where required, Unity compilation, network simulation or a real Android device test. Repository validation is not proof of a playable build or a functioning online service.
