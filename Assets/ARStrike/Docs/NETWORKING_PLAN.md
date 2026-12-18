# Multiplayer implementation plan

## Current state

The repository includes Netcode for GameObjects as a Unity package dependency and a small session-state enum. No NetworkManager, transport configuration, lobby service, relay, server, matchmaking, or synchronized gameplay is wired yet.

## Requirements

- Match capacity must be enforced between 2 and 8 players.
- The authoritative match owner/server must validate player joins and gameplay events.
- Clients must not decide their own damage, premium entitlements, or vest-consumption results.
- Player movement, match phase, health, equipment, and vest state must be synchronized.
- Disconnect and reconnect behavior must be explicit and tested.

## Topology decision

The initial integration should compare:
1. Host-client sessions for a low-cost prototype.
2. Dedicated authoritative servers for production fairness and availability.

Do not commit to a relay provider or paid hosting model until latency, expected concurrent users, operating cost, and target regions have been reviewed.

## Security note

A client-side premium flag is only a prototype gate. Production premium unlocks must be verified by a trusted backend or platform receipt-validation flow. The client must never be treated as the source of truth for purchases or competitive combat outcomes.
