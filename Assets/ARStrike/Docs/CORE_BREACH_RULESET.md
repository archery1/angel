# AR STRIKE — Core Breach ruleset

This is the original AR STRIKE competitive ruleset. It borrows broad tactical-shooter conventions (rounds, two teams, objective pressure and controlled weapon roles) without copying Counter-Strike maps, art, names, economy values or proprietary assets.

## Match format

- Match size: 2–8 players, split into Blue and Red teams (1v1 through 4v4). Team sizes may differ by one player in odd-sized lobbies; alternating slots keep them balanced.
- Regulation: best of 9 rounds; first team to 5 round wins takes the match.
- Side swap: after round 4, teams exchange attacking and defending roles.
- No respawns during a live competitive round.
- Team assignment alternates by lobby slot, then the server validates and finalizes teams. Blue receives the extra slot in an odd-sized lobby.
- Friendly fire is disabled in the initial ruleset to make small mobile matches easier to read.

## Round flow

1. **Loadout phase — 12 seconds.** Players select one unlocked weapon and may equip the one-hit vest if they own it. The initial ruleset has no in-match cash economy; paid access is handled outside the match through verified entitlements.
2. **Live round — up to 120 seconds.** Red attacks first; Blue defends. The attacking team can activate the Core at Site A or Site B.
3. **Core activation — 4 seconds.** The player must remain in the interaction area and cannot fire while activating.
4. **Core countdown — 35 seconds.** If the countdown expires, attackers win.
5. **Disarm — 6 seconds.** Defenders must remain in the interaction area; taking damage or leaving cancels progress.
6. **Round result.** Attackers win by successful activation followed by countdown expiry, or by eliminating all defenders. Defenders win by disarming the Core, eliminating all attackers before activation, or surviving the round timer before a successful activation.

The first production implementation must define edge cases on the server: simultaneous elimination and activation, player disconnect during activation, overtime policy if a future mode has a tied score, and round reset ordering.

## Combat and equipment

- Base health: 100.
- No passive health regeneration during a live round.
- The optional armor vest absorbs exactly one incoming hit in full, then breaks for the rest of that round. It does not regenerate and is not a second health bar.
- Ammo is finite. Each successful shot consumes one round; an empty magazine cannot fire.
- Reload transfers only existing reserve ammunition into the magazine. No reserve ammunition is created.
- Weapon profiles have different roles: the free rifle is the reliable all-rounder, the free sidearm rewards precision, the premium carbine trades rate of fire for range and accuracy, the DMR trades sustained damage for long-range precision, and the SMG is specialized for close quarters.
- Premium weapons are intended as sidegrades, not pay-to-win upgrades. No premium profile may exceed the free rifle's theoretical body-shot damage per second; longer range, tighter spread or handling must be balanced by rate of fire, magazine size or reload time.
- Premium access is an entitlement, not a local Boolean in production. A trusted service validates receipts and the game server checks the entitlement before allowing an item in a match.

## Initial movement baseline

- Tactical walk speed: 4.5 m/s.
- Crouch speed: 2.1 m/s.
- No sprint in competitive mode; movement audio and animation must eventually make footsteps readable.
- Jump height: 1.1 m. Airborne accuracy is penalized; crouching while stationary improves precision.
- Movement and camera input are separated so touch controls can be tuned without changing server movement rules.

These are initial tuning values, not immutable design decisions. They should be play-tested on Android devices at 30 and 60 FPS before being called balanced.

## Practice scene

The offline practice scene is generated from the same industrial Core Breach arena builder as the multiplayer scene, preserving the same lanes, cover layout, A/B site markers, lighting and navigation landmarks. It has a local first-person player, runtime touch HUD, four respawning targets distributed across the center and both site approaches, and a touch return-to-lobby control. The lobby exposes a separate PRACTICE RANGE entry that does not start matchmaking or require a dedicated server. Practice remains a weapons-and-movement range, not a competitive Core Breach match; objective interactions are exercised only in networked matches.
