# AR STRIKE

Android-first tactical team shooter project. The first designed mode is **Core Breach**, an original 1v1–4v4 round-based objective mode.

## Current repository capability

The repository now contains:
- Unity 6 project baseline and Netcode for GameObjects dependency.
- A generated greybox arena with two objective-site markers and cover lanes.
- A runtime first-person practice player with mobile movement, drag-look, fire, reload, crouch and jump controls.
- A finite-ammunition hitscan prototype with weapon cadence, range, spread and reload timing.
- Five fictional weapon balance profiles: two free and three premium-locked.
- Free Rifle A starts with 3 × 60-round magazines (60 loaded + 120 reserve).
- Respawning practice targets.
- Core Breach rules and team balancing definitions for 2–8 players.
- Deterministic Core Breach match/objective state machines for loadout/live/result phases, 9-round scoring, side swaps, plant/disarm countdowns, detonation and elimination outcomes.
- .NET CI tests for team sizes, round flow, objective timing, 180-round ammo consumption/reload and premium weapon DPS parity.

## Build the practice scene

1. Open this repository with Unity Editor **6000.7.1f1**.
2. Allow Package Manager to resolve Packages/manifest.json.
3. Select **AR STRIKE > Generate Prototype Arena Scene**.
4. Open Assets/ARStrike/Scenes/ARStrike_Prototype.unity and press Play.
5. In Editor, use WASD, hold right mouse button to look, left mouse button to fire, R to reload, Ctrl to crouch and Space to jump. On Android, use the on-screen joystick, drag-look surface and action controls.

The runtime scene generator creates a greybox training range and practice targets. The Core Breach state machines are tested as a pure C# rules layer, but actual site interaction, online match orchestration and server-authoritative combat are not yet connected. This is a gameplay prototype, not a finished production map or complete competitive match.

## Competitive rules

See Assets/ARStrike/Docs/CORE_BREACH_RULESET.md.

## Multiplayer architecture

See Assets/ARStrike/Docs/NETWORKING_PLAN.md. Unity Netcode must own competitive movement and combat results. Cloudflare Durable Objects are reserved for lobby/matchmaking coordination, not high-frequency authoritative FPS simulation.

## Important status

The repository workflow checks project configuration and expected source files. It does **not** run the Unity Editor, compile the Unity C# assemblies, produce an APK, connect real players or deploy Cloudflare services. Those release gates remain open until the required Unity build environment and service configuration are available.
