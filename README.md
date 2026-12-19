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
- Authenticated server connection approval with short-lived single-use join tickets, plus a dedicated Cloudflare matchmaking Worker using separate queue and match-room Durable Objects.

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
5. For a production dedicated server, set ARSTRIKE_GAME_SERVER_TOKEN in the server process environment and start with --ar-server --ar-match-id=MATCH_ID --ar-port=7777.

Clients must receive matchId and a short-lived joinTicket from the trusted matchmaking backend and set them with ARStrikeNetworkBootstrap.SetJoinTicket(...) before StartClient(). QA clients can use --ar-client --ar-address=SERVER_IP --ar-port=7777 --ar-match-id=MATCH_ID --ar-ticket=OPAQUE_TICKET.

## Matchmaking Worker

See cloudflare/ar-strike-matchmaking/README.md. The Worker source and SQLite-backed Durable Objects coordinate internal matchmaking and one-time ticket consumption. It requires two Cloudflare secrets and a real, publicly reachable Unity dedicated-server endpoint. The upstream identity provider must call the queue API only after verifying the player identity. Until a host and identity provider are configured, queue results intentionally remain matched_waiting_for_server.

## Competitive rules and architecture

- Core Breach rules: Assets/ARStrike/Docs/CORE_BREACH_RULESET.md
- Networking architecture and release gates: Assets/ARStrike/Docs/NETWORKING_PLAN.md

## Validation boundaries

GitHub Actions compiles and tests the pure C# domain rules, validates project/source structure and checks the matchmaking Worker JavaScript syntax. It does **not** run the Unity Editor, compile Unity assemblies, generate scenes/prefabs, build an APK, prove multiplayer connectivity or provision game servers. Those remain release gates.
