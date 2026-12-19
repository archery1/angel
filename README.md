# AR STRIKE

Android-first tactical team shooter. The original game mode is **Core Breach**, designed for 1v1 through 4v4 round-based objective matches.

## Project baseline

- Unity Editor: **6000.7.1f1**
- Netcode for GameObjects: **3.3.1**
- Unity Transport: **6.7.0**
- Target platform: Android first
- Match capacity: 2–8 players, balanced into Blue and Red teams

## Gameplay already represented in source

- A separate offline practice prototype with first-person movement, touch look, movement joystick, fire, reload, crouch and jump.
- Finite-ammunition hitscan logic with rate of fire, effective range, spread and reload time.
- Five fictional weapon balance profiles: two free and three premium-locked.
- Free Rifle A starts with three 60-round magazines: 60 loaded and 120 reserve.
- A one-hit armor vest component.
- A respawning practice-target component and a greybox practice-scene generator.
- Pure C# Core Breach match and objective state machines, covered by CI tests.
- A server-authoritative multiplayer source layer, Unity multiplayer scene/prefab generator and mobile network HUD.
- Unity Authentication anonymous player sessions, server-verified JWT identity, authenticated regional matchmaking, short-lived single-use join tickets, and a dedicated Cloudflare Worker using separate queue and match-room Durable Objects.

## Create the offline practice scene

1. Open the repository with Unity Editor **6000.7.1f1**.
2. Allow Package Manager to resolve Packages/manifest.json.
3. Select **AR STRIKE > Generate Prototype Arena Scene**.
4. Open Assets/ARStrike/Scenes/ARStrike_Prototype.unity and press Play. Editor controls: WASD, hold right mouse button to look, left mouse button to fire, R to reload, Ctrl to crouch and Space to jump. Android uses the on-screen joystick, look surface and action controls.

## Create the multiplayer test scene

1. Select **AR STRIKE > Generate Multiplayer Arena Scene**.
2. Open Assets/ARStrike/Scenes/ARStrike_Multiplayer.unity.
3. Press Play and use the development-only Network QA panel.
4. Start **Host (QA)** in one instance and join from a second instance using the host's reachable address. This bypass is limited to Editor/Development builds.
5. For a production dedicated server, set ARSTRIKE_GAME_SERVER_TOKEN, ARSTRIKE_SERVER_LEASE_TOKEN, ARSTRIKE_MATCH_ID, ARSTRIKE_PUBLIC_ADDRESS and ARSTRIKE_REGION in the server process environment, then start with --ar-server --ar-port=7777. The fleet manager receives the per-match serverLeaseToken from the allocator and passes it unchanged as ARSTRIKE_SERVER_LEASE_TOKEN. Optionally set ARSTRIKE_PUBLIC_PORT when the public UDP port differs from the listen port. The server registers this match endpoint and maintains its heartbeat automatically.

Clients must receive matchId and a short-lived joinTicket from the trusted matchmaking backend and set them with ARStrikeNetworkBootstrap.SetJoinTicket(...) before StartClient(). At the end of a completed match, the mobile HUD shows the result and a **Find Next Match** action. It waits until the dedicated server closes the old room and releases the previous queue entry, then obtains a new single-use ticket and reconnects. QA clients can use --ar-client --ar-address=SERVER_IP --ar-port=7777 --ar-match-id=MATCH_ID --ar-ticket=OPAQUE_TICKET.

## Matchmaking Worker

See cloudflare/ar-strike-matchmaking/README.md. Unity Authentication is used for anonymous player sign-in (the SDK restores an existing cached session where possible). The Worker validates the ID/access JWT with Unity's published JWKS and requires the Worker variable UNITY_PROJECT_ID to match the verified token claim. The first release still needs the Unity project linked in the Dashboard and its project ID configured in Cloudflare. Anonymous accounts are not portable unless linked to a recoverable platform identity. The Worker now requires a per-match server endpoint registered with a fresh heartbeat; it no longer assumes one static game-server address. An external fleet manager still has to poll the pending-match lease API, preserve the returned per-match serverLeaseToken, and provision a reachable UDP Unity server before queue results can become playable. Reassignment rotates that token, fences stale server processes and revokes their outstanding join tickets.

## Dedicated-server fleet

The provider-neutral Docker fleet manager, Linux Unity server image template, configuration and security notes are documented in `fleet-manager/README.md`. It requires an already provisioned Linux host with public UDP ingress; it does not create paid infrastructure automatically.

## Competitive rules and architecture

- Core Breach rules: Assets/ARStrike/Docs/CORE_BREACH_RULESET.md
- Networking architecture and release gates: Assets/ARStrike/Docs/NETWORKING_PLAN.md

## Validation boundaries

GitHub Actions compiles and tests the pure C# domain rules, validates project/source structure and checks the matchmaking Worker JavaScript syntax. It does **not** run the Unity Editor, compile Unity assemblies, generate scenes/prefabs, build an APK, prove multiplayer connectivity or provision game servers. Those remain release gates.
