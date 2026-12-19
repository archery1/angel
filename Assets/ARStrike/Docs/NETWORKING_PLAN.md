# Multiplayer and backend architecture

## Authority model

AR STRIKE uses a server-authoritative competitive model. A client submits input intent; the server decides accepted movement, weapon cadence, ammo use, hit raycasts, damage, armor consumption, team assignment, Core interactions and match results. Clients never submit a claimed hit target or damage amount.

The current network code is a prototype integration layer. It is not a security-reviewed anti-cheat system and is not ready for public competitive deployment.

## Implemented source scaffolding

- **ARStrikeNetworkPlayer**: owner-scoped input/interaction RPCs, clamped and rate-limited movement/aim, server movement, ammo, hitscan, damage and one-hit vest.
- **ARStrikeNetworkMatchController**: server-owned 2–8 player lobby and Core Breach round state.
- **CoreSiteVolume**: server-side objective-site validation.
- **ARStrikeNetworkBootstrap**: direct UDP startup. Production dedicated-server connections now fail closed unless the connection carries a match-scoped ticket that is consumed by the trusted Worker. The local Host bypass exists only in Editor/Development builds.
- **ARStrikeJoinTicketPayload**: versioned, bounded connection payload DTO. The client obtains a ticket from a trusted matchmaking backend and passes it through SetJoinTicket or the development command-line path.
- **cloudflare/ar-strike-matchmaking**: dedicated Worker source, Wrangler config, queue coordinator and per-match ticket room.

## Matchmaking and ticket security

The Cloudflare Worker uses two SQLite-backed Durable Object classes:

1. **QueueCoordinator** — one instance per region/mode; queue entries are grouped into matches of 2–8 players after an 8-second collection window (or immediately when the queue reaches eight).
2. **MatchRoom** — one instance per match; holds immutable member IDs and short-lived, single-use join tickets. Ticket consumption uses a single conditional SQL update, so concurrent attempts cannot both succeed.

The Worker has separate service credentials:

- **MATCHMAKING_SERVICE_TOKEN** for the upstream identity/matchmaking backend.
- **GAME_SERVER_SERVICE_TOKEN** for the Unity dedicated-server process.

The Unity server reads ARSTRIKE_GAME_SERVER_TOKEN only from its process environment. The value is not serialized into the scene, Inspector, Android package, or source repository. On each connection request, Unity validates the bounded JSON payload and expected match ID, marks the connection pending, and asks the Worker to consume the ticket. An unavailable validator, missing token, expired ticket, wrong match or replay is rejected.

The matchmaker endpoint accepts only verified player IDs from the trusted upstream backend. It does not expose a public route that lets an arbitrary Android client choose or impersonate a player ID. The identity provider still must be connected before public users can enter the queue.

## Local network test path

- **Host (QA)** is available only in Editor/Development builds and intentionally bypasses tickets for local testing.
- **Dedicated server**: launch a server process with ARSTRIKE_GAME_SERVER_TOKEN set and --ar-server --ar-match-id=MATCH_ID --ar-port=7777.
- **Client**: obtain matchId and joinTicket from the trusted matchmaker, then call SetJoinTicket(matchId, joinTicket) before StartClient(). QA builds can also pass --ar-client --ar-address=SERVER_IP --ar-port=7777 --ar-match-id=MATCH_ID --ar-ticket=OPAQUE_TICKET.

The direct Unity Transport path uses UDP. DNS/host firewall and router rules must expose the configured UDP port.

## Remaining production work

1. Connect the trusted identity provider (guest/account identity, session renewal, abuse controls and account bans) to the internal queue API.
2. Provision a real dedicated-server host, configure GAME_SERVER_HOST, set the game-server environment secret, and verify UDP reachability.
3. Add server fleet allocation, health/heartbeat, regional capacity, reconnect tickets and graceful room shutdown.
4. Add premium weapon and vest entitlement verification from a trusted payment service.
5. Add lag compensation, client prediction/reconciliation, rate limits, packet-loss/latency tests and security review.
6. Compile the Unity project in Editor 6000.7.1f1, generate the scene/prefab, and run two- through eight-client sessions on Android devices.

## Release boundaries

The repository validation workflow does not run Unity Editor, compile Unity assemblies, generate scenes/prefabs, build an APK, prove internet UDP connectivity or provision dedicated servers. Source validation and a successful Worker health check do not replace those release gates.
