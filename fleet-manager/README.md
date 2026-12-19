# AR STRIKE dedicated-server fleet manager

This is a provider-neutral Docker fleet manager for Linux hosts that expose public UDP ports. It connects the Worker's 45-second per-match allocator lease to one Unity Dedicated Server container per match. It does not create virtual machines or configure cloud firewalls; run it on a host or VM that already has Docker Engine and a public UDP port range.

## Host requirements

- Linux host with Docker Engine installed and permission to create/start/stop containers.
- Public static DNS name or IPv4 address in `PUBLIC_GAME_HOST`.
- Firewall/security-group rules allowing inbound UDP `UDP_PORT_MIN–UDP_PORT_MAX`.
- A Linux Unity Dedicated Server image built from this repository's Unity project, with its executable configured as the image entrypoint.
- Cloudflare Worker deployed with `MATCHMAKING_SERVICE_TOKEN` and `GAME_SERVER_SERVICE_TOKEN` secrets configured.

The Docker image must listen on UDP port 7777 by default and pass trailing command-line arguments to the Unity executable. The manager publishes one host UDP port to that container port for each match.

Export a Linux x86_64 Dedicated Server build from Unity to `Build/LinuxServer/`. Then build the runtime image from the repository root, using the exact executable filename produced by Unity:

```bash
docker build -f fleet-manager/Dockerfile \\
  --build-arg SERVER_EXECUTABLE=ARSTRIKE_Server.x86_64 \\
  --tag arstrike-server:latest .
```

Replace `ARSTRIKE_Server.x86_64` with the actual Linux server executable name. The complete Unity build folder, including its `_Data` directory, must be present in `Build/LinuxServer/`; this generated build is not committed to Git.

## Build and run

From the repository root:

```bash
node --version
node --test fleet-manager/manager.test.mjs
node fleet-manager/manager.mjs
```

Set the environment below in the service manager (systemd, Docker Compose, or another secret manager). Do not commit an env file containing real tokens.

| Variable | Required | Default | Meaning |
|---|---:|---|---|
| `MATCHMAKING_SERVICE_TOKEN` | Yes | — | Worker allocator secret; manager only |
| `ARSTRIKE_GAME_SERVER_TOKEN` | Yes | — | Must equal Cloudflare's dedicated-server secret |
| `FLEET_WORKER_ID` | Yes | — | Stable ID across manager restarts, e.g. `fleet-eu-main` |
| `FLEET_REGION` | No | `eu` | `eu`, `us` or `asia` |
| `PUBLIC_GAME_HOST` | Yes | — | Public DNS name or IP, without scheme or path |
| `GAME_SERVER_IMAGE` | Yes | — | Prebuilt Linux Unity Dedicated Server image |
| `UDP_PORT_MIN` | No | `22000` | First public UDP port in the fleet range |
| `UDP_PORT_MAX` | No | `22999` | Last public UDP port in the fleet range |
| `GAME_SERVER_LISTEN_PORT` | No | `7777` | UDP port inside the container |
| `MAX_SERVER_CONTAINERS` | No | `8` | Maximum concurrently running match containers |
| `ARSTRIKE_MATCHMAKING_URL` | No | Worker URL | Matchmaking Worker base URL |
| `POLL_INTERVAL_MS` | No | `2500` | Poll interval |
| `REQUEST_TIMEOUT_MS` | No | `10000` | Worker request timeout |
| `DOCKER_BIN` | No | `docker` | Docker CLI executable |

## Allocation lifecycle

1. Poll `GET /internal/servers/next-match?region=...&mode=core-breach&workerId=...` using the fleet-manager secret.
2. Validate the returned match ID, player count, worker ID and opaque `serverLeaseToken`.
3. Reconcile any existing container with the same match ID. If its SHA-256 lease fingerprint matches and it is running, do not create a duplicate. If a replacement lease arrives, stop and remove the stale container.
4. Create one Unity server container with a unique public UDP host port. Pass the match-specific lease token only through a temporary mode-0600 env file; delete that file immediately after Docker has created the container.
5. The Unity process registers its endpoint and sends a heartbeat every 10 seconds. A new allocator claim rotates the token, revokes old join tickets and causes the old process to receive HTTP 409 and exit. On normal match completion, the server waits 12 seconds for the result panel to be shown, then shuts down its network transport and exits so Docker can release the container resources.
6. The manager prunes only stopped containers carrying its own `com.arstrike.managed=true` label.

The manager never logs either service token or the returned lease token. The fleet-manager secret is not forwarded into game-server containers.

## Operational safety

- Use the same `FLEET_WORKER_ID` after restart. A different worker ID cannot renew the current 45-second lease until it expires.
- Keep the Worker secrets separate; do not use `MATCHMAKING_SERVICE_TOKEN` as `ARSTRIKE_GAME_SERVER_TOKEN`.
- Restrict Docker socket access. A process with Docker access is effectively privileged on the host.
- Limit firewall ingress to the configured UDP range and only expose the manager host's required management access.
- The manager starts no more than `MAX_SERVER_CONTAINERS` at once. When capacity is full it keeps polling with the same worker identity and waits for capacity.
- A Docker host and image are prerequisites; this code does not provision paid compute, DNS, a certificate, or firewall rules.
- No live multiplayer test is claimed until a public UDP host is provisioned and tested from an external network.
