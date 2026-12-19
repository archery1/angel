# Multiplayer and backend architecture

## Authority model

AR STRIKE uses a server-authoritative competitive model. A client submits input intent; the server decides accepted movement, weapon cadence, ammo use, hit raycasts, damage, armor consumption, team assignment, Core interactions and match results. Clients never submit a claimed hit target or damage amount.

The current network code is a prototype integration layer. It is not a security-reviewed anti-cheat system and is not ready for public competitive deployment.

## Implemented source scaffolding

The following code is now present:

- `ARStrikeNetworkPlayer`: NGO player NetworkBehaviour. It accepts owner-scoped input/interaction RPCs, rate-limits and clamps movement/aim input, simulates CharacterController movement on the server, consumes weapon ammo on the server, performs server-side hitscan, applies head/body damage and consumes the one-hit vest. Health, team, weapon, ammo, vest, Core-carrier, aim and round-reset state are NetworkVariables.
- `ARStrikeNetworkMatchController`: server-owned lobby/match coordinator. It discovers spawned player objects, enforces the 2–8 capacity, starts a 12-second warmup countdown, balances teams, assigns side-based spawn points and a Core carrier, advances the tested Core Breach match state, handles elimination and transfers an unarmed Core when its carrier dies or disconnects.
- `CoreSiteVolume`: server-side volume query for Core Site A and B. Client overlap events are not accepted as proof of being in a site.
- `ARStrikeNetworkBootstrap`: direct Unity Transport session startup for local QA and dedicated-server processes. It includes a capacity-only connection approval check and development UI.
- `ARStrikeNetworkMobileHud`: network-owner touch controls for movement, camera look, fire, reload, interaction, crouch and jump. All gameplay actions are sent to the server.
- `MultiplayerProjectBuilder`: Editor menu that generates a separate multiplayer arena, two Core site volumes, spawn markers, a NetworkManager, a match-controller scene NetworkObject and a registered network player prefab.

The Editor generator preserves the offline practice-scene generator and creates a separate scene at `Assets/ARStrike/Scenes/ARStrike_Multiplayer.unity`. The scene and prefab are generated only after running the menu inside Unity; they are not checked into GitHub as generated binary assets.

## Local network test path

The generated scene uses Unity Transport over UDP:

- **Host (QA)**: development-only host and client in one process.
- **Dedicated server**: launch a server build with `--ar-server --ar-port=7777`.
- **Client**: launch a client build with `--ar-client --ar-address=SERVER_IP --ar-port=7777`.

The host UI is useful for editor testing, but the host has an inherent trust advantage. Use a dedicated server for production competition.

Connection approval currently checks the player-capacity limit and whether a match has started. It does **not** authenticate accounts or validate cryptographically signed session tickets. Do not expose this prototype endpoint to the public internet as a production service.

## Required production work

1. Configure a public dedicated-server host or Unity Relay and prove UDP reachability.
2. Add Unity Authentication or a trusted identity provider and validate short-lived signed join tickets in connection approval.
3. Move room reservation, matchmaking queue, party/ready state, session metadata and reconnect reservations to a dedicated AR STRIKE Cloudflare Worker with one Durable Object per room.
4. Keep high-frequency hit simulation, ammo, movement and match state on the Unity authoritative server; Cloudflare room coordination must not become the FPS simulation authority.
5. Add reconnect/host-loss handling, rate limits, server-side input validation, lag/latency tests and security review.
6. Run two- through eight-client sessions, packet-loss/latency simulations and Android device tests before release.

## Cloudflare

A dedicated AR STRIKE Cloudflare Worker and Durable Object have **not** been created or deployed yet. Existing unrelated Workers must not be overwritten. Use a new Worker name, dedicated namespace migration, secrets and deployment route when implementing room coordination.

## Important boundaries

- Premium weapon and vest entitlements are not yet connected to a trusted payment-validation service. The network player deliberately treats premium entitlement as false until the server can obtain a verified entitlement.
- Player movement has server authority but no client-side prediction/reconciliation yet. Latency responsiveness needs tuning and testing.
- Network hit results and state values have source code but have not yet been compiled in Unity or exercised with two physical client instances.
- No APK or public server has been produced by the current repository workflow.
