# Multiplayer and backend architecture

## Authority model

AR STRIKE uses a server-authoritative competitive model. A client submits input intent; the server decides accepted movement, weapon cadence, ammo use, hit raycasts, damage, armor consumption, team assignment, Core interactions and match results. Clients never submit a claimed hit target or damage amount.

The current network code is a prototype integration layer. It is not a security-reviewed anti-cheat system and is not ready for public competitive deployment.

## Implemented source scaffolding

- **ARStrikeNetworkPlayer**: owner-scoped input/interaction RPCs, clamped and rate-limited movement/aim, server movement, ammo, hitscan, damage and one-hit vest.
- **ARStrikeNetworkMatchController**: server-owned 2–8 player lobby and Core Breach round state.
- **CoreSiteVolume**: server-side objective-site validation.
- **ARStrikeUnityAuthentication** and **ARStrikeMatchmakingClient**: initialize Unity Services, recover/sign in an anonymous player identity, validate the ID token in Cloudflare, join the regional queue and start the UDP client only after a one-time ticket is returned.
- **ARStrikeNetworkBootstrap**: direct UDP startup. Production dedicated-server connections now fail closed unless the connection carries a match-scoped ticket that is consumed by the trusted Worker. The local Host bypass exists only in Editor/Development builds.
- **ARStrikeJoinTicketPayload**: versioned, bounded connection payload DTO. The client obtains a ticket from a trusted matchmaking backend and passes it through SetJoinTicket or the development command-line path. At match end, the mobile HUD presents the final score and a Find Next Match action; the client waits for the server to close the previous room and release its queue entry before obtaining a new ticket and reconnecting.
- **cloudflare/ar-strike-matchmaking**: dedicated Worker source, Wrangler config, queue coordinator, per-match ticket room, endpoint heartbeat tracking and allocator lease recovery. The provider-neutral Docker fleet-manager source and tests live under **fleet-manager/**.

## Matchmaking and ticket security

The Cloudflare Worker uses two SQLite-backed Durable Object classes:

1. **QueueCoordinator** — one instance per region/mode; queue entries are grouped into matches of 2–8 players after an 8-second collection window (or immediately when the queue reaches eight).
2. **MatchRoom** — one instance per match; holds immutable member IDs and short-lived, single-use join tickets. Ticket consumption uses a single conditional SQL update, so concurrent attempts cannot both succeed.

The Worker has separate service credentials:

- **MATCHMAKING_SERVICE_TOKEN** for the upstream identity/matchmaking backend.
- **GAME_SERVER_SERVICE_TOKEN** for the Unity dedicated-server process.

The Unity client uses Unity Authentication SDK 3.8.0 and sends its short-lived access/ID token to the Worker. The Unity server reads ARSTRIKE_GAME_SERVER_TOKEN and ARSTRIKE_SERVER_LEASE_TOKEN only from its process environment. Ticket-consumption and match-closure requests require both the shared server service credential and the current match-scoped lease token. The MatchRoom compares the SHA-256 lease digest with the latest assignment; ticket consumption also includes that digest in the conditional SQL update, while match closure validates the assignment inside the same synchronous transaction that closes the room. A fenced server receives HTTP 409 and cannot consume tickets or close a reassigned match. When the authoritative match reaches MatchOver, the server closes the Worker match room, revokes unused tickets and releases all queue slots. The value is not serialized into the scene, Inspector, Android package, or source repository. On each connection request, Unity validates the bounded JSON payload and expected match ID, marks the connection pending, and asks the Worker to consume the ticket. An unavailable validator, missing token, expired ticket, wrong match, stale server lease or replay is rejected.

The public queue endpoints accept a Unity Authentication ID/access token, verify its RS256 signature against Unity's JWKS (cached for eight hours), and check issuer, expiry, not-before, subject and the configured Unity project ID. The player ID is derived only from the verified JWT subject; a client-supplied player ID is ignored. The internal service-token routes remain available for trusted backend automation.

## Local network test path

- **Host (QA)** is available only in Editor/Development builds and intentionally bypasses tickets for local testing.
- **Dedicated server**: launch a server process with ARSTRIKE_GAME_SERVER_TOKEN and ARSTRIKE_SERVER_LEASE_TOKEN set, plus --ar-server --ar-match-id=MATCH_ID --ar-port=7777. The lease token is issued by the fleet allocator for this exact match; it is not a global credential.
- **Client**: obtain matchId and joinTicket from the trusted matchmaker, then call SetJoinTicket(matchId, joinTicket) before StartClient(). QA builds can also pass --ar-client --ar-address=SERVER_IP --ar-port=7777 --ar-match-id=MATCH_ID --ar-ticket=OPAQUE_TICKET.

The direct Unity Transport path uses UDP. DNS/host firewall and router rules must expose the configured UDP port. The allocator treats an endpoint as healthy only while its heartbeat is no more than 30 seconds old. When a previously registered endpoint goes stale, the allocator rotates the lease token immediately, even before the 45-second claim lease expires; the old process is fenced and outstanding unused join tickets are revoked.

## Remaining production work

1. Link the Unity project in the Unity Dashboard and configure the exact UNITY_PROJECT_ID Worker binding. Set MATCHMAKING_SERVICE_TOKEN and GAME_SERVER_SERVICE_TOKEN through Cloudflare secrets; do not put them in source control or the Android client. Add platform account linking and account-recovery flows before public release.
2. Deploy and verify the latest branch Worker source. The currently deployed Worker version predates the latest stale-endpoint and per-match lease protections; verify live health, authenticated queue, server registration/heartbeat, stale takeover, ticket consumption and match closure before enabling real matchmaking.
3. Provision a real Linux host with Docker and public UDP ingress. Build the Unity Linux Dedicated Server into Build/LinuxServer, run the fleet manager with a stable workerId, and verify capacity limits, per-match UDP ports, health monitoring and graceful replacement on that host.
4. Complete verified purchase entitlements for three premium weapons and the one-hit armor vest using the selected store's trusted receipt-verification service. The current gameplay source intentionally keeps premium equipment locked until server-side purchase validation exists.
5. Add lag compensation, client prediction/reconciliation, reconnect policy, rate limits, packet-loss/latency tests, anti-cheat review and load testing.
6. Compile the entire Unity project in Editor 6000.7.1f1, generate and inspect the scenes/prefabs, and run two- through eight-client sessions on Android devices before producing a signed release APK.

## Release boundaries

The repository validation workflow does not run Unity Editor, compile Unity assemblies, generate scenes/prefabs, build an APK, prove internet UDP connectivity or provision dedicated servers. Source validation and a successful Worker health check do not replace those release gates.
