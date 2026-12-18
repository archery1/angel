# AR STRIKE

Android-first multiplayer action game project.

## Repository status

This repository is being initialized from a clean starting point. The current commit contains the project specification and Unity project skeleton; it is **not yet a playable or tested game build**.

## Baseline game rules

- Match size: 2–8 players.
- Weapons: 2 free weapon choices and 3 premium-locked choices.
- Armor vest: absorbs exactly one incoming hit, then becomes unavailable until reset for a new round.
- Android is the first target platform.

Premium unlocks are represented as catalog availability only. No payment provider, purchase flow, or real-money transaction has been implemented.

## Technical baseline

- Unity Editor: **6000.7.1f1**.
- Multiplayer package: **Netcode for GameObjects 3.3.0**.
- Runtime code is kept separate from Unity Editor tooling.
- Multiplayer sessions, matchmaking, synchronization, mobile controls, and production builds are not implemented yet.

## Create the prototype arena

After opening this folder as a Unity project, use:

`AR STRIKE > Generate Prototype Arena Scene`

This creates a simple greybox arena scene and adds it to Build Settings.

## Important limitation

GitHub stores and versions the project files. It does not run the Unity Editor or provide a live 3D game preview. The repository validation workflow checks project structure and configuration, not Unity compilation or gameplay.
