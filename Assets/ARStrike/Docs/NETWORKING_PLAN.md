# Multiplayer and backend architecture

## Required authority boundary

AR STRIKE is a competitive first-person game. The client must never be authoritative for hit results, health, armor consumption, ammo grants, team assignment, match outcomes, premium entitlements or objective completion.

## Current deterministic gameplay rules

The repository includes pure C# domain models in `Assets/ARStrike/Scripts/Match`:
- `CoreBreachMatchState` owns loadout/live/result phases, round timers, first-to-five scoring, side changes and elimination outcomes.
- `CoreObjectiveState` owns plant, interruption, active countdown, disarm, detonation and deterministic boundary handling.
- These models are exercised in the .NET CI test project. They are not yet wired to Unity world interactions or NGO NetworkVariables/RPCs; the server integration remains a required milestone.

## Unity game simulation

Use Netcode for GameObjects for the 2–8 player GameObject-based match, with a server-authoritative topology:
- Clients send input/intent; the server simulates accepted movement and validates firing, hit distance, fire cadence, ammunition, reloads, damage, vest consumption and objective interactions.
- Persistent state (health, ammo, team, round phase, score, objective state) is synchronized with NetworkVariables.
- Short-lived events (shot effects, hit confirmation, round announcements) use RPCs.
- Player spawn/despawn and ownership changes are server-controlled.
- A dedicated server is the production target. A host session may be used for development only and must be clearly marked as less resistant to host advantage.

Unity's current competitive multiplayer quickstart follows the same core pattern: clients submit input while gameplay-relevant movement is calculated on the server. NGO's server-authoritative ownership model keeps spawning and state changes under server control.

## Cloudflare responsibilities

Use Cloudflare Durable Objects for coordination, not the high-frequency FPS simulation:
- One Durable Object per room/matchmaking ticket group, never one global room actor.
- Queue joining, party reservation, ready state, room capacity (2–8), balanced team assignment, session metadata, and reconnect reservation.
- WebSocket messages are for lobby/presence/control events, not a replacement for the Unity game transport or authoritative 30/60 Hz hit simulation.
- Persist important room state before broadcasting; restore connection metadata after hibernation.
- Rate-limit joins and validate short-lived signed session tickets before accepting player identity.

A Cloudflare Worker / Durable Object dedicated to AR STRIKE has not yet been deployed. Existing unrelated Workers must not be repurposed or overwritten.

## Production prerequisites not yet configured

- Unity Gaming Services identity/session/Relay or a dedicated-server hosting provider.
- A server build and deployment environment with health checks and region selection.
- Short-lived signed join tickets and trusted purchase-entitlement verification.
- Cloudflare Worker name, Durable Object namespace migration, secrets and deployment route.
- Reconnect, packet-loss, latency, anti-cheat and load tests.

## Why this split

Netcode for GameObjects is appropriate for smaller GameObject-based matches. Cloudflare Durable Objects are appropriate for consistent room coordination and long-lived WebSocket presence. Neither the Worker nor a lobby Durable Object should decide a competitive hit by trusting a client-reported target or damage number.
