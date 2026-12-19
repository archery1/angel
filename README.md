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
- A separate server-authoritative multiplayer source layer: network player, round coordinator, objective-site validation, player/team/health/ammo/vest NetworkVariables and touch controls.
- A Unity Editor generator for the multiplayer scene and network player prefab.

## Create the offline practice scene

1. Open the repository with Unity Editor **6000.7.1f1**.
2. Allow Package Manager to resolve `Packages/manifest.json`.
3. Select **AR STRIKE > Generate Prototype Arena Scene**.
4. Open `Assets/ARStrike/Scenes/ARStrike_Prototype.unity` and press Play.
5. Editor controls: WASD, hold right mouse button to look, left mouse button to fire, R to reload, Ctrl to crouch and Space to jump. Android uses the on-screen joystick, look surface and action controls.

## Create the multiplayer test scene

1. Select **AR STRIKE > Generate Multiplayer Arena Scene**.
2. Open `Assets/ARStrike/Scenes/ARStrike_Multiplayer.unity`.
3. Press Play and use the development-only Network QA panel.
4. Start **Host (QA)** in one instance and join from a second instance using the host's reachable address.
5. For a server process, launch a build with `--ar-server --ar-port=7777`. Join with `--ar-client --ar-address=SERVER_IP --ar-port=7777`.

The direct Unity Transport path is for local/LAN integration testing. A reachable public server, firewall/UDP configuration, Unity Authentication or signed join-ticket validation, Relay or dedicated-server hosting, matchmaking and production operations are not yet configured. Host mode is not the production competitive topology.

## Competitive rules

See `Assets/ARStrike/Docs/CORE_BREACH_RULESET.md`.

## Multiplayer architecture and release status

See `Assets/ARStrike/Docs/NETWORKING_PLAN.md` and `Assets/ARStrike/Docs/ROADMAP.md`.

GitHub Actions compiles and runs the pure C# domain test project and statically validates the Unity source structure. It does **not** run the Unity Editor, compile the Unity assemblies, generate the scenes/prefab, build an APK, prove multiplayer connectivity or deploy Cloudflare services. Those steps remain release gates until an actual Unity build environment and the required service configuration are available.
