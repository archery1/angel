# AR STRIKE development roadmap

## Phase 0 — Repository foundation
- [x] Unity project skeleton and package manifest.
- [x] 2–8 player rules, two free and three premium weapon slots.
- [x] One-hit vest component.
- [x] Greybox arena generator and repository validation.

## Phase 1 — Offline Android gameplay prototype
- [x] First-person CharacterController movement and camera aim.
- [x] Runtime mobile HUD with movement joystick, drag-look, fire, reload, crouch and jump.
- [x] Finite ammo, fire cadence, hitscan range, movement spread and reload timing.
- [x] Free Rifle A: three 60-round magazines (180 rounds at match start).
- [x] Five distinct fictional weapon balance profiles.
- [x] Respawning practice targets and generated greybox arena.
- [ ] Unity Editor compilation and actual Android device play-test.
- [ ] Tune touch sensitivity, performance and HUD layout on multiple screen sizes.

## Phase 2 — Core Breach match loop
- [x] Define 1v1 through 4v4 team format, best-of-9, side swap and round timing.
- [x] Define Core activation/disarm and win conditions.
- [x] Deterministic team-slot balancing rules.
- [x] Implement deterministic Core Breach match/objective state machines for phase timing, team sides, score, Core plant/disarm, detonation, elimination and round wins.
- [ ] Wire Core Site A/B triggers and interaction controls into the Unity scene and connect the state machine to the server-authoritative NGO match component.
- [ ] Add animation, sound cues, kill feed, spectator state and reconnect handling.

## Phase 3 — Online multiplayer
- [x] Select server-authoritative NGO architecture.
- [x] Define Cloudflare Durable Object responsibilities for matchmaking and room coordination.
- [ ] Configure Unity Transport, Lobby/Relay or dedicated server hosting.
- [ ] Create network player prefabs and secure server-side hit validation.
- [ ] Sync movement, health, ammo, team, vest and match phase.
- [ ] Build a new AR STRIKE Cloudflare matchmaking Worker and Durable Object; do not modify unrelated Workers.
- [ ] Test 2–8 concurrent clients, packet loss, latency and disconnect recovery.

## Phase 4 — Inventory and Android release
- [ ] Connect verified purchase entitlements for three premium weapons and armor vest.
- [ ] Define transparent prices and restore-purchase handling.
- [ ] Configure Android package identity, signing, icons, orientation and privacy disclosures.
- [ ] Produce signed Android build and verify install/update behavior.
- [ ] Device QA, crash reporting, anti-cheat review and store submission.

## Release gate

A feature is not complete until it passes its relevant automated checks and, where required, Unity compilation, network simulation or a real Android device test. Repository validation is not proof of a playable build or a functioning online service.
