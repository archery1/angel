# AR STRIKE Matchmaking Worker

A dedicated Cloudflare Worker for trusted matchmaking coordination. It never simulates real-time player movement, weapon fire, hit detection or match state; those remain on the Unity dedicated server.

## Architecture

- One SQLite-backed QueueCoordinator Durable Object per region and mode (for example **eu:core-breach**).
- One SQLite-backed MatchRoom Durable Object per match.
- Queue windows collect 2–8 players for up to 8 seconds, then assign a room.
- Each player receives one 90-second opaque join ticket for that room. The same active ticket is returned while it remains valid.
- Ticket consumption is atomic and single-use. When the authoritative dedicated server finishes the match, it closes the room, revokes unused tickets and releases queue records so all participants may search again. The room stores a SHA-256 digest for validation and keeps the short-lived token only inside its private Durable Object storage so an authenticated backend can safely retry status reads.
- The matchmaker API and dedicated-server ticket-consumption API use different bearer secrets.
- The worker exposes no public endpoint that accepts an arbitrary player ID. Only a trusted backend may call queue endpoints after it has verified a player identity.

## Endpoints

The Unity player-facing queue endpoints use the player's Unity Authentication ID/access token. The Worker verifies the RS256 signature using Unity's official JWKS, refreshes the JWKS cache every eight hours (or on unknown key ID), checks expiry, not-before and subject, validates issuer when present, and binds identity to the configured project ID. If the optional project_id JWT claim is absent, it verifies the signed player against Unity's project-scoped Get Player API and caches that token's membership result until token expiry. The player ID is derived only from the signed subject. It never trusts a player ID in the request body.

- `POST /v1/queue/{region}/core-breach/join` — bearer Unity Authentication ID/access token; body `{}`.
- `GET /v1/queue/{region}/core-breach/status` — same token; player ID is derived from the verified JWT.
- `POST /v1/queue/{region}/core-breach/leave` — same token; body `{}`.

These authenticated player routes coexist with the internal service-token endpoints below.

    GET /health
    POST /internal/queue/{region}/core-breach/join
    GET /internal/queue/{region}/core-breach/status?playerId=...
    POST /internal/queue/{region}/core-breach/leave
    GET /internal/servers/next-match?region=eu&mode=core-breach&workerId=fleet-eu-01
    Response: { "state": "pending_server", "matchId": "MATCH_ID", "serverLeaseToken": "opaque-match-scoped-token", ... }
    POST /internal/servers/register
    POST /internal/servers/heartbeat

The server-facing registration, heartbeat, ticket-consumption and match-closure endpoints accept the JSON bodies below:

    POST /internal/servers/register
    { "matchId": "MATCH_ID", "leaseToken": "opaque-match-scoped-token", "address": "game.example.net", "port": 7777 }

    POST /internal/servers/heartbeat
    { "matchId": "MATCH_ID", "leaseToken": "opaque-match-scoped-token" }
    POST /internal/tickets/consume
    { "matchId": "MATCH_ID", "ticket": "OPAQUE_TICKET", "leaseToken": "opaque-match-scoped-token" }
    POST /internal/matches/{matchId}/close
    { "matchId": "MATCH_ID", "leaseToken": "opaque-match-scoped-token" }

Queue routes and the pending-server allocator require MATCHMAKING_SERVICE_TOKEN. Server registration, heartbeat, ticket consumption and match closure require GAME_SERVER_SERVICE_TOKEN. In addition, server operations that mutate a match must carry its match-scoped leaseToken. The Worker compares its SHA-256 digest with the latest assignment inside synchronous transactions for assignment, registration, heartbeats and match closure; ticket consumption also includes the digest in its conditional SQL update. Endpoint registration cannot be resurrected by a request that began before a lease rotation, and stale-server recovery uses compare-and-swap on the old queue lease to prevent parallel takeovers. A fenced server with only the shared service secret cannot consume tickets or close a reassigned match. The pending-server allocator requires a stable workerId. It grants a 45-second per-match lease and returns an opaque serverLeaseToken scoped to that match assignment. Repeat the poll with the same workerId to renew while provisioning; the token remains stable during the same claim and rotates when a new claim takes over. The MatchRoom stores only a SHA-256 digest of the token. A registered endpoint is healthy only while its heartbeat is no more than 30 seconds old. If a previously registered endpoint becomes stale, the allocator immediately rotates the lease token even if the 45-second allocator lease has not expired; this fences the old process, closes its endpoint, and revokes unconsumed join tickets so the fleet can replace it. A match waiting for its first server does not trigger this stale-endpoint takeover path. Old server instances receive HTTP 409 and shut themselves down. Use one stable workerId per fleet-manager process or region.

Supported regions are **eu**, **us**, and **asia**; supported mode is **core-breach**.

Required Worker variable (not a password, but must be exact): `UNITY_PROJECT_ID`, copied from the Unity Dashboard project settings. The Worker rejects all player tokens until this value is configured.

## Configuration

Cloudflare Worker secrets (never commit these values):

- **MATCHMAKING_SERVICE_TOKEN**: used only by the trusted identity/matchmaking backend.
- **GAME_SERVER_SERVICE_TOKEN**: used only by the Unity dedicated-server process.

Dedicated-server process environment:

- **ARSTRIKE_PUBLIC_ADDRESS**: the public DNS name or IP for this server's match UDP endpoint. Do not include a scheme or path.
- **ARSTRIKE_PUBLIC_PORT**: public UDP port; defaults to the server's listening port.
- **ARSTRIKE_REGION**: **eu**, **us** or **asia**; defaults to **eu**.

Unity dedicated-server process environment:

- **ARSTRIKE_GAME_SERVER_TOKEN**: must equal the Cloudflare GAME_SERVER_SERVICE_TOKEN.
- **ARSTRIKE_SERVER_LEASE_TOKEN**: opaque per-match token returned by /internal/servers/next-match; pass it unchanged into the matching server process. Never reuse it for another match.
- **ARSTRIKE_MATCHMAKING_URL**: optional; defaults to **https://ar-strike-matchmaking.zojajiali4.workers.dev**.
- **ARSTRIKE_MATCH_ID**: match ID claimed by the fleet allocator; alternatively pass **--ar-match-id=...**.
- **ARSTRIKE_PUBLIC_ADDRESS** and optional **ARSTRIKE_PUBLIC_PORT**: this server's reachable UDP endpoint.

The server refuses production startup when its match ID, service credential, per-match lease token, public address or public port is missing. It registers the endpoint after starting, sends a heartbeat every 10 seconds, and shuts down when its lease is fenced or the match closes.

The Unity client receives matchId and joinTicket from the trusted matchmaking backend and passes them to ARStrikeNetworkBootstrap.SetJoinTicket(...). For the current QA command-line path, the client can use **--ar-match-id=... --ar-ticket=...**. Never put either service secret in an Android build.

## Important release boundary

This Worker coordinates queue and ticket state, tracks an exclusive short-lived server-allocation lease per pending match and validates each server's registered UDP endpoint. It does not provision a cloud VM or open UDP ports. A separate fleet manager must poll the pending-match endpoint, start one fresh Unity server process with the assigned match ID, and expose its UDP port. The same stable workerId must be used while provisioning and retrying. The player client signs in through Unity Authentication, and the Worker validates Unity's signed JWT before accepting queue actions. Until that backend and a game-server host are connected, the Worker can form rooms but reports matched_waiting_for_server; it does not pretend a playable internet match is available.

## Deploy with Wrangler

From this directory:

1. Run **npx wrangler deploy**.
2. Set MATCHMAKING_SERVICE_TOKEN and GAME_SERVER_SERVICE_TOKEN with **npx wrangler secret put ...**.
3. Connect an external dedicated-server fleet manager using the MATCHMAKING_SERVICE_TOKEN. It must poll /internal/servers/next-match with a stable workerId and launch the returned match ID.
4. Launch each Unity server with ARSTRIKE_GAME_SERVER_TOKEN, ARSTRIKE_SERVER_LEASE_TOKEN, ARSTRIKE_MATCH_ID, ARSTRIKE_PUBLIC_ADDRESS, ARSTRIKE_PUBLIC_PORT and ARSTRIKE_REGION. The server lease token must be copied from that match's allocator response.

The repository CI checks source contracts and JavaScript syntax. A live Worker health check and end-to-end Unity test remain separate release gates.
