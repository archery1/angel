# AR STRIKE development roadmap

## Phase 0 — Repository foundation

- [x] Create a clean Unity project structure.
- [x] Record the 2–8 player match rule.
- [x] Record two free and three premium weapon slots.
- [x] Implement the one-hit armor-vest rule as a local prototype component.
- [x] Add an Editor tool that generates a greybox arena scene.
- [x] Add repository structure/configuration validation.

## Phase 1 — Playable offline prototype

- [ ] Create the Android player bootstrap and touch controls.
- [ ] Add player movement, camera control, and spawn handling.
- [ ] Add a basic match start/end loop.
- [ ] Add a local weapon firing and reload prototype.
- [ ] Add a small, optimized test arena.
- [ ] Verify on a real Android device.

## Phase 2 — Online multiplayer

- [ ] Select and document the lobby/relay or server-hosting topology.
- [ ] Implement host creation and client joining.
- [ ] Enforce the 2–8 player limit on the authoritative side.
- [ ] Synchronize player state, movement, match state, health, and vest use.
- [ ] Handle disconnects, reconnects, and host loss.
- [ ] Test latency, packet loss, and concurrent sessions.

## Phase 3 — Combat and inventory

- [ ] Implement the five weapon definitions and their distinct balancing data.
- [ ] Make the first two weapons available without a purchase.
- [ ] Keep the other three locked until a verified entitlement is provided.
- [ ] Implement authoritative hit validation, reload, and ammunition rules.
- [ ] Ensure the vest absorbs one hit only and cannot be reused in the same round.

## Phase 4 — Android delivery

- [ ] Configure Android package identity, icons, orientation, and permissions.
- [ ] Optimize memory, graphics, network traffic, and battery use.
- [ ] Add crash reporting and privacy disclosures where required.
- [ ] Produce a signed Android build and test installation/update behavior.

## Release gate

A feature is not marked complete until it has passed its relevant automated checks and, where needed, a real gameplay/device test. A successful repository workflow is not proof that the Unity project compiles or that multiplayer works.
