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
- **cloudflare/ar-strike-matchmaking**: dedicated Worker source, Wrangler config, queue coordinator and per-match ticket room.

## Matchmaking and ticket security

The Cloudflare Worker uses two SQLite-backed Durable Object classes:

1. **QueueCoordinator** — one instance per region/mode; queue entries are grouped into matches of 2–8 players after an 8-second collection window (or immediately when the queue reaches eight).
2. **MatchRoom** — one instance per match; holds immutable member IDs and short-lived, single-use join tickets. Ticket consumption uses a single conditional SQL update, so concurrent attempts cannot both succeed.

The Worker has separate service credentials:

- **MATCHMAKING_SERVICE_TOKEN** for the upstream identity/matchmaking backend.
- **GAME_SERVER_SERVICE_TOKEN** for the Unity dedicated-server process.

The Unity client uses Unity Authentication SDK 3.8.0 and sends its short-lived access/ID token to the Worker. The Unity server reads ARSTRIKE_GAME_SERVER_TOKEN only from its process environment. When the authoritative match reaches MatchOver, the server closes the Worker match room, revokes unused tickets and releases all queue slots. This permits players to search again after the match instead of remaining stuck in a completed queue record. The value is not serialized into the scene, Inspector, Android package, or source repository. On each connection request, Unity validates the bounded JSON payload and expected match ID, marks the connection pending, and asks the Worker to consume the ticket. An unavailable validator, missing token, expired ticket, wrong match or replay is rejected.

The public queue endpoints accept a Unity Authentication ID/access token, verify its RS256 signature against Unity's JWKS (cached for eight hours), and check issuer, expiry, not-before, subject and the configured Unity project ID. The player ID is derived only from the verified JWT subject; a client-supplied player ID is ignored. The internal service-token routes remain available for trusted backend automation.

## Local network test path

- **Host (QA)** is available only in Editor/Development builds and intentionally bypasses tickets for local testing.
- **Dedicated server**: launch a server process with ARSTRIKE_GAME_SERVER_TOKEN and ARSTRIKE_SERVER_LEASE_TOKEN set, plus --ar-server --ar-match-id=MATCH_ID --ar-port=7777. The lease token is issued by the fleet allocator for this exact match; it is not a global credential.
- **Client**: obtain matchId and joinTicket from the trusted matchmaker, then call SetJoinTicket(matchId, joinTicket) before StartClient(). QA builds can also pass --ar-client --ar-address=SERVER_IP --ar-port=7777 --ar-match-id=MATCH_ID --ar-ticket=OPAQUE_TICKET.

The direct Unity Transport path uses UDP. DNS/host firewall and router rules must expose the configured UDP port.

## Remaining production work

1. Link the Unity project in the Unity Dashboard and set the matching UNITY_PROJECT_ID Worker binding. The first client identity currently uses Unity anonymous sign-in; add platform account linking and account-recovery flows before public release.
2. Provision a real public UDP dedicated-server fleet and a fleet manager. The manager must poll /internal/servers/next-match with a stable workerId, keep the returned serverLeaseToken private and pass it as ARSTRIKE_SERVER_LEASE_TOKEN to the exact match process, along with ARSTRIKE_MATCH_ID, ARSTRIKE_GAME_SERVER_TOKEN, ARSTRIKE_PUBLIC_ADDRESS, ARSTRIKE_PUBLIC_PORT and ARSTRIKE_REGION.
3. Complete the fleet manager's provider adapter, UDP reachability checks, capacity limits, reconnect tickets and graceful process lifecycle. The Worker now rotates a per-match lease token on takeover, revokes old join tickets and fences the previous server instance.
4. Add premium weapon and vest entitlement verification from a trusted payment service.
5. Add lag compensation, client prediction/reconciliation, rate limits, packet-loss/latency tests and security review.
6. Compile the Unity project in Editor 6000.7.1f1, generate the scene/prefab, and run two- through eight-client sessions on Android devices.

## Release boundaries

The repository validation workflow does not run Unity Editor, compile Unity assemblies, generate scenes/prefabs, build an APK, prove internet UDP connectivity or provision dedicated servers. Source validation and a successful Worker health check do not replace those release gates.
