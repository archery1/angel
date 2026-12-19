import { DurableObject } from "cloudflare:workers";

const QUEUE_WINDOW_MS = 8000;
const MAX_WAIT_MS = 60000;
const JOIN_TICKET_TTL_SECONDS = 90;
const MAX_PLAYERS = 8;
const MIN_PLAYERS = 2;

function json(data, status) {
  return new Response(JSON.stringify(data), {
    status: status || 200,
    headers: {
      "content-type": "application/json; charset=utf-8",
      "cache-control": "no-store"
    }
  });
}

function constantTimeEqual(left, right) {
  if (typeof left !== "string" || typeof right !== "string" || left.length !== right.length) return false;
  let difference = 0;
  for (let i = 0; i < left.length; i++) difference |= left.charCodeAt(i) ^ right.charCodeAt(i);
  return difference === 0;
}

function hasBearer(request, expected) {
  if (!expected) return false;
  const header = request.headers.get("authorization") || "";
  if (!header.startsWith("Bearer ")) return false;
  return constantTimeEqual(header.slice(7), expected);
}

async function readJson(request) {
  const raw = await request.text();
  if (raw.length > 16384) throw new Error("request_too_large");
  try {
    return JSON.parse(raw);
  } catch {
    throw new Error("invalid_json");
  }
}

function validPlayerId(value) {
  return typeof value === "string" && /^[A-Za-z0-9._:-]{3,80}$/.test(value);
}

function validMatchId(value) {
  return typeof value === "string" && /^[A-Za-z0-9._:-]{8,80}$/.test(value);
}

function validServerLeaseToken(value) {
  return typeof value === "string" && /^[A-Za-z0-9_-]{32,128}$/.test(value);
}

function tokenFromRandomBytes(bytes) {
  let binary = "";
  for (let i = 0; i < bytes.length; i++) binary += String.fromCharCode(bytes[i]);
  return btoa(binary).replace(/\+/g, "-").replace(/\//g, "_").replace(/=+$/g, "");
}

async function sha256Hex(value) {
  const digest = await crypto.subtle.digest("SHA-256", new TextEncoder().encode(value));
  return Array.from(new Uint8Array(digest)).map((byte) => byte.toString(16).padStart(2, "0")).join("");
}

function parseRegionMode(region, mode) {
  const normalizedRegion = String(region || "").toLowerCase();
  const normalizedMode = String(mode || "").toLowerCase();
  if (!["eu", "us", "asia"].includes(normalizedRegion)) return null;
  if (normalizedMode !== "core-breach") return null;
  return { region: normalizedRegion, mode: normalizedMode };
}



let unityJwksCache = null;
let unityJwksFetchedAt = 0;
const UNITY_JWKS_URL = "https://player-auth.services.api.unity.com/.well-known/jwks.json";
const UNITY_JWKS_TTL_MS = 8 * 60 * 60 * 1000;
const UNITY_TOKEN_ISSUER = "https://player-auth.services.api.unity.com";

function decodeJwtJson(segment) {
  const normalized = segment.replace(/-/g, "+").replace(/_/g, "/");
  const padded = normalized + "=".repeat((4 - normalized.length % 4) % 4);
  const binary = atob(padded);
  const bytes = new Uint8Array(binary.length);
  for (let i = 0; i < binary.length; i++) bytes[i] = binary.charCodeAt(i);
  return JSON.parse(new TextDecoder().decode(bytes));
}

function decodeJwtBytes(segment) {
  const normalized = segment.replace(/-/g, "+").replace(/_/g, "/");
  const padded = normalized + "=".repeat((4 - normalized.length % 4) % 4);
  const binary = atob(padded);
  const bytes = new Uint8Array(binary.length);
  for (let i = 0; i < binary.length; i++) bytes[i] = binary.charCodeAt(i);
  return bytes;
}

async function getUnityJwks(forceRefresh) {
  const now = Date.now();
  if (!forceRefresh && unityJwksCache && now - unityJwksFetchedAt < UNITY_JWKS_TTL_MS) {
    return unityJwksCache;
  }

  const response = await fetch(UNITY_JWKS_URL, {
    headers: { "accept": "application/json" }
  });
  if (!response.ok) throw new Error("unity_jwks_unavailable");

  const document = await response.json();
  if (!document || !Array.isArray(document.keys) || document.keys.length === 0) {
    throw new Error("unity_jwks_invalid");
  }

  unityJwksCache = document;
  unityJwksFetchedAt = now;
  return document;
}



let unityProjectVerificationCache = new Map();

async function verifyUnityProjectMembership(playerId, projectId, token, expiresAt) {
  const tokenFingerprint = await sha256Hex(token);
  const now = Date.now();
  const cachedExpiry = unityProjectVerificationCache.get(tokenFingerprint);
  if (cachedExpiry && cachedExpiry > now) return true;

  const response = await fetch(
    "https://player-auth.services.api.unity.com/v1/users/" + encodeURIComponent(playerId),
    {
      method: "GET",
      headers: {
        "ProjectId": projectId,
        "Authorization": "Bearer " + token,
        "accept": "application/json"
      }
    }
  );

  if (response.status === 401 || response.status === 403 || response.status === 404) {
    return false;
  }
  if (!response.ok) throw new Error("unity_project_membership_unavailable");

  const user = await response.json();
  if (!user || user.id !== playerId || user.disabled === true) return false;

  if (unityProjectVerificationCache.size > 1000) {
    for (const [key, expiry] of unityProjectVerificationCache.entries()) {
      if (expiry <= now) unityProjectVerificationCache.delete(key);
    }
    if (unityProjectVerificationCache.size > 1000) {
      unityProjectVerificationCache.clear();
    }
  }

  unityProjectVerificationCache.set(tokenFingerprint, Math.min(expiresAt * 1000, now + UNITY_JWKS_TTL_MS));
  return true;
}

async function verifyUnityIdToken(token, env) {
  const expectedProjectId = String(env.UNITY_PROJECT_ID || "").trim();
  if (!expectedProjectId) return { ok: false, configurationMissing: true };
  if (typeof token !== "string" || token.length < 80 || token.length > 8192) {
    return { ok: false };
  }

  const parts = token.split(".");
  if (parts.length !== 3) return { ok: false };

  let header;
  let claims;
  let signature;
  try {
    header = decodeJwtJson(parts[0]);
    claims = decodeJwtJson(parts[1]);
    signature = decodeJwtBytes(parts[2]);
  } catch {
    return { ok: false };
  }

  if (!header || header.alg !== "RS256" || typeof header.kid !== "string" || !header.kid) {
    return { ok: false };
  }

  try {
    let jwks = await getUnityJwks(false);
    let jwk = jwks.keys.find((candidate) =>
      candidate.kid === header.kid &&
      candidate.kty === "RSA" &&
      candidate.alg === "RS256" &&
      candidate.use === "sig"
    );

    if (!jwk) {
      jwks = await getUnityJwks(true);
      jwk = jwks.keys.find((candidate) =>
        candidate.kid === header.kid &&
        candidate.kty === "RSA" &&
        candidate.alg === "RS256" &&
        candidate.use === "sig"
      );
    }
    if (!jwk) return { ok: false };

    const publicKey = await crypto.subtle.importKey(
      "jwk",
      jwk,
      { name: "RSASSA-PKCS1-v1_5", hash: "SHA-256" },
      false,
      ["verify"]
    );

    const signingInput = new TextEncoder().encode(parts[0] + "." + parts[1]);
    const signatureValid = await crypto.subtle.verify(
      { name: "RSASSA-PKCS1-v1_5" },
      publicKey,
      signature,
      signingInput
    );
    if (!signatureValid) return { ok: false };

    const now = Math.floor(Date.now() / 1000);
    if ((claims.iss && claims.iss !== UNITY_TOKEN_ISSUER) ||
        !Number.isFinite(claims.exp) || claims.exp <= now ||
        !Number.isFinite(claims.nbf) || claims.nbf > now + 30 ||
        typeof claims.sub !== "string" || !validPlayerId(claims.sub) ||
        (claims.project_id && claims.project_id !== expectedProjectId)) {
      return { ok: false };
    }

    const projectMember = await verifyUnityProjectMembership(
      claims.sub,
      expectedProjectId,
      token,
      claims.exp
    );
    if (!projectMember) return { ok: false };

    return { ok: true, playerId: claims.sub, expiresAt: claims.exp };
  } catch {
    return { ok: false, verificationUnavailable: true };
  }
}

function getBearerToken(request) {
  const header = request.headers.get("authorization") || "";
  return header.startsWith("Bearer ") ? header.slice(7) : "";
}

function validPublicServerAddress(value) {
  if (typeof value !== "string") return false;
  const host = value.trim().toLowerCase();
  if (!host || host.length > 253 || host.includes("://") || host.includes("/") || /\s/.test(host)) return false;
  if (!/^[a-z0-9.:-]+$/.test(host)) return false;
  if (host === "localhost" || host === "0.0.0.0" || host === "::1") return false;
  if (/^127\./.test(host) || /^10\./.test(host) || /^192\.168\./.test(host) ||
      /^169\.254\./.test(host) || /^172\.(1[6-9]|2\d|3[01])\./.test(host) || /^0\./.test(host)) return false;
  return true;
}

export class QueueCoordinator extends DurableObject {
  constructor(ctx, env) {
    super(ctx, env);
    this.env = env;
    ctx.blockConcurrencyWhile(async () => {
      ctx.storage.sql.exec(
        "CREATE TABLE IF NOT EXISTS queue_entries (" +
        "player_id TEXT PRIMARY KEY, queued_at INTEGER NOT NULL, match_id TEXT, matched_at INTEGER)"
      );
      ctx.storage.sql.exec(
        "CREATE INDEX IF NOT EXISTS idx_queue_waiting ON queue_entries(match_id, queued_at)"
      );
      ctx.storage.sql.exec(
        "CREATE TABLE IF NOT EXISTS matches (" +
        "match_id TEXT PRIMARY KEY, created_at INTEGER NOT NULL, player_ids_json TEXT NOT NULL, provisioned INTEGER NOT NULL DEFAULT 0, finished_at INTEGER)"
      );
      ctx.storage.sql.exec(
        "CREATE TABLE IF NOT EXISTS server_claims (" +
        "match_id TEXT PRIMARY KEY, worker_id TEXT NOT NULL, lease_until INTEGER NOT NULL, lease_token TEXT NOT NULL DEFAULT '')"
      );
      try {
        ctx.storage.sql.exec("ALTER TABLE server_claims ADD COLUMN lease_token TEXT NOT NULL DEFAULT ''");
      } catch {
        // Column already exists on upgraded SQLite-backed Durable Objects.
      }
      try {
        ctx.storage.sql.exec("ALTER TABLE matches ADD COLUMN finished_at INTEGER");
      } catch {
        // Column already exists on upgraded SQLite-backed Durable Objects.
      }
    });
  }

  async enqueue(playerId) {
    if (!validPlayerId(playerId)) throw new Error("invalid_player_id");
    const now = Date.now();
    const previous = this.ctx.storage.sql.exec(
      "SELECT match_id FROM queue_entries WHERE player_id = ?",
      playerId
    ).toArray()[0];
    if (previous && previous.match_id) {
      const previousMatch = this.ctx.storage.sql.exec(
        "SELECT finished_at FROM matches WHERE match_id = ?",
        previous.match_id
      ).toArray()[0];
      if (!previousMatch || previousMatch.finished_at == null) {
        return await this.getStatus(playerId);
      }
      this.ctx.storage.sql.exec(
        "DELETE FROM queue_entries WHERE player_id = ? AND match_id = ?",
        playerId,
        previous.match_id
      );
    }

    this.ctx.storage.sql.exec(
      "DELETE FROM queue_entries WHERE match_id IS NULL AND queued_at < ?",
      now - MAX_WAIT_MS
    );
    this.ctx.storage.sql.exec(
      "INSERT OR IGNORE INTO queue_entries(player_id, queued_at, match_id, matched_at) VALUES(?, ?, NULL, NULL)",
      playerId,
      now
    );

    const waiting = this.ctx.storage.sql.exec(
      "SELECT COUNT(*) AS count FROM queue_entries WHERE match_id IS NULL"
    ).one().count;

    if (waiting >= MAX_PLAYERS) {
      await this.formMatch();
    } else if (waiting > 0) {
      await this.ctx.storage.setAlarm(now + QUEUE_WINDOW_MS);
    }

    return await this.getStatus(playerId);
  }

  async leave(playerId) {
    if (!validPlayerId(playerId)) throw new Error("invalid_player_id");
    const existing = this.ctx.storage.sql.exec(
      "SELECT match_id FROM queue_entries WHERE player_id = ?",
      playerId
    ).toArray()[0];
    if (existing && existing.match_id) return { state: "matched", matchId: existing.match_id };

    this.ctx.storage.sql.exec(
      "DELETE FROM queue_entries WHERE player_id = ? AND match_id IS NULL",
      playerId
    );
    const waiting = this.ctx.storage.sql.exec(
      "SELECT COUNT(*) AS count FROM queue_entries WHERE match_id IS NULL"
    ).one().count;
    if (waiting === 0) await this.ctx.storage.deleteAlarm();
    return { state: "left" };
  }

  async getStatus(playerId) {
    if (!validPlayerId(playerId)) throw new Error("invalid_player_id");
    const row = this.ctx.storage.sql.exec(
      "SELECT player_id, queued_at, match_id, matched_at FROM queue_entries WHERE player_id = ?",
      playerId
    ).toArray()[0];
    if (!row) return { state: "not_queued", playerId };

    if (!row.match_id) {
      return {
        state: "waiting",
        playerId,
        queuedAt: row.queued_at,
        queueSize: this.ctx.storage.sql.exec(
          "SELECT COUNT(*) AS count FROM queue_entries WHERE match_id IS NULL"
        ).one().count
      };
    }

    const match = this.ctx.storage.sql.exec(
      "SELECT match_id, player_ids_json, provisioned FROM matches WHERE match_id = ?",
      row.match_id
    ).toArray()[0];
    if (!match) return { state: "provisioning", playerId, matchId: row.match_id };

    if (!match.provisioned) {
      await this.ensureRoomProvisioned(match);
    }

    return {
      state: "matched",
      playerId,
      matchId: match.match_id,
      playerCount: JSON.parse(match.player_ids_json).length,
      matchedAt: row.matched_at
    };
  }


  async getNextUnassignedMatch(workerId) {
    if (typeof workerId !== "string" || !/^[A-Za-z0-9._:-]{3,80}$/.test(workerId)) {
      throw new Error("invalid_worker_id");
    }

    const matches = this.ctx.storage.sql.exec(
      "SELECT match_id, player_ids_json, created_at FROM matches " +
      "WHERE finished_at IS NULL AND provisioned = 1 ORDER BY created_at ASC LIMIT 50"
    ).toArray();

    for (const match of matches) {
      const room = this.env.MATCH_ROOMS.getByName(match.match_id);
      const endpointState = await room.getServerEndpointState(match.match_id);
      if (endpointState && endpointState.healthy) continue;

      // A server that registered but stopped heartbeating is not the same as
      // a match that is still waiting for its first server. Fence stale
      // processes immediately instead of waiting for the allocator lease.
      const staleRegisteredServer = Boolean(endpointState && endpointState.registered && !endpointState.healthy);
      let expectedStaleLeaseToken = "";
      if (staleRegisteredServer) {
        const currentClaim = this.ctx.storage.sql.exec(
          "SELECT lease_token FROM server_claims WHERE match_id = ?",
          match.match_id
        ).toArray()[0];
        if (!currentClaim || !currentClaim.lease_token || !endpointState.leaseTokenHash) continue;
        const currentClaimHash = await sha256Hex(currentClaim.lease_token);
        if (!constantTimeEqual(endpointState.leaseTokenHash, currentClaimHash)) continue;
        expectedStaleLeaseToken = currentClaim.lease_token;
      }

      const now = Date.now();
      const leaseUntil = now + 45000;
      const proposedLeaseToken = tokenFromRandomBytes(crypto.getRandomValues(new Uint8Array(32)));
      const staleFlag = staleRegisteredServer ? 1 : 0;
      const claim = this.ctx.storage.transactionSync(() => this.ctx.storage.sql.exec(
        "INSERT INTO server_claims(match_id, worker_id, lease_until, lease_token) VALUES(?, ?, ?, ?) " +
        "ON CONFLICT(match_id) DO UPDATE SET worker_id = excluded.worker_id, lease_until = excluded.lease_until, " +
        "lease_token = CASE WHEN " +
        "(? = 1 AND server_claims.lease_token = ?) OR " +
        "(? = 0 AND (server_claims.lease_until <= ? OR server_claims.lease_token = '' OR server_claims.worker_id = ?)) " +
        "THEN excluded.lease_token ELSE server_claims.lease_token END " +
        "WHERE (? = 1 AND server_claims.lease_token = ?) OR " +
        "(? = 0 AND (server_claims.lease_until <= ? OR server_claims.worker_id = ?)) " +
        "RETURNING match_id, worker_id, lease_until, lease_token",
        match.match_id, workerId, leaseUntil, proposedLeaseToken,
        staleFlag, expectedStaleLeaseToken, staleFlag, now, workerId,
        staleFlag, expectedStaleLeaseToken, staleFlag, now, workerId
      ).toArray()[0]);

      if (claim) {
        const assignment = await this.env.MATCH_ROOMS.getByName(match.match_id).assignServer(
          match.match_id,
          claim.worker_id,
          claim.lease_token,
          claim.lease_until
        );
        if (!assignment || !assignment.assigned) continue;

        return {
          state: "pending_server",
          matchId: match.match_id,
          playerCount: JSON.parse(match.player_ids_json).length,
          createdAt: match.created_at,
          claimWorkerId: claim.worker_id,
          claimExpiresAt: claim.lease_until,
          serverLeaseToken: claim.lease_token
        };
      }
    }
    return null;
  }

  async releaseMatch(matchId) {
    if (!validMatchId(matchId)) throw new Error("invalid_match_id");
    const existing = this.ctx.storage.sql.exec(
      "SELECT match_id FROM matches WHERE match_id = ?",
      matchId
    ).toArray()[0];
    if (!existing) return { released: false, reason: "match_not_found", matchId };

    const now = Date.now();
    this.ctx.storage.transactionSync(() => {
      this.ctx.storage.sql.exec(
        "UPDATE matches SET finished_at = COALESCE(finished_at, ?) WHERE match_id = ?",
        now,
        matchId
      );
      this.ctx.storage.sql.exec(
        "DELETE FROM queue_entries WHERE match_id = ?",
        matchId
      );
      this.ctx.storage.sql.exec(
        "DELETE FROM server_claims WHERE match_id = ?",
        matchId
      );
    });
    return { released: true, matchId };
  }

  async alarm() {
    await this.formMatch();
    const now = Date.now();
    this.ctx.storage.sql.exec(
      "DELETE FROM queue_entries WHERE match_id IS NULL AND queued_at < ?",
      now - MAX_WAIT_MS
    );
    const waiting = this.ctx.storage.sql.exec(
      "SELECT COUNT(*) AS count FROM queue_entries WHERE match_id IS NULL"
    ).one().count;

    if (waiting > 0) {
      await this.ctx.storage.setAlarm(now + QUEUE_WINDOW_MS);
    }
  }

  async formMatch() {
    const waiting = this.ctx.storage.sql.exec(
      "SELECT player_id, queued_at FROM queue_entries WHERE match_id IS NULL ORDER BY queued_at ASC LIMIT ?",
      MAX_PLAYERS
    ).toArray();
    if (waiting.length < MIN_PLAYERS) return null;

    const matchId = crypto.randomUUID();
    const playerIds = waiting.map((entry) => entry.player_id);
    const now = Date.now();
    const placeholders = playerIds.map(() => "?").join(",");

    this.ctx.storage.transactionSync(() => {
      this.ctx.storage.sql.exec(
        "INSERT INTO matches(match_id, created_at, player_ids_json, provisioned) VALUES(?, ?, ?, 0)",
        matchId,
        now,
        JSON.stringify(playerIds)
      );
      const assigned = this.ctx.storage.sql.exec(
        "UPDATE queue_entries SET match_id = ?, matched_at = ? " +
        "WHERE match_id IS NULL AND player_id IN (" + placeholders + ") RETURNING player_id",
        matchId,
        now,
        ...playerIds
      ).toArray();
      if (assigned.length !== playerIds.length) throw new Error("queue_assignment_conflict");
    });

    await this.ensureRoomProvisioned({
      match_id: matchId,
      player_ids_json: JSON.stringify(playerIds),
      provisioned: 0
    });
    return { matchId, playerIds };
  }

  async ensureRoomProvisioned(match) {
    if (Number(match.provisioned) === 1) return;
    const playerIds = JSON.parse(match.player_ids_json);
    await this.env.MATCH_ROOMS.getByName(match.match_id).initializePlayers(match.match_id, playerIds);
    this.ctx.storage.sql.exec(
      "UPDATE matches SET provisioned = 1 WHERE match_id = ?",
      match.match_id
    );
  }
}

export class MatchRoom extends DurableObject {
  constructor(ctx, env) {
    super(ctx, env);
    ctx.blockConcurrencyWhile(async () => {
      ctx.storage.sql.exec(
        "CREATE TABLE IF NOT EXISTS match_players (" +
        "player_id TEXT PRIMARY KEY, match_id TEXT NOT NULL, joined_at INTEGER NOT NULL)"
      );
      ctx.storage.sql.exec(
        "CREATE TABLE IF NOT EXISTS join_tickets (" +
        "ticket_hash TEXT PRIMARY KEY, ticket_value TEXT NOT NULL, player_id TEXT NOT NULL, " +
        "match_id TEXT NOT NULL, expires_at INTEGER NOT NULL, consumed_at INTEGER)"
      );
      ctx.storage.sql.exec(
        "CREATE INDEX IF NOT EXISTS idx_tickets_player ON join_tickets(match_id, player_id, expires_at)"
      );
      ctx.storage.sql.exec(
        "CREATE TABLE IF NOT EXISTS match_status (match_id TEXT PRIMARY KEY, closed_at INTEGER)"
      );
      ctx.storage.sql.exec(
        "CREATE TABLE IF NOT EXISTS server_endpoints (" +
        "match_id TEXT PRIMARY KEY, address TEXT NOT NULL, port INTEGER NOT NULL, " +
        "registered_at INTEGER NOT NULL, heartbeat_at INTEGER NOT NULL, closed_at INTEGER)"
      );
      ctx.storage.sql.exec(
        "CREATE TABLE IF NOT EXISTS server_assignments (" +
        "match_id TEXT PRIMARY KEY, worker_id TEXT NOT NULL, token_hash TEXT NOT NULL, " +
        "claim_expires_at INTEGER NOT NULL, assigned_at INTEGER NOT NULL)"
      );
    });
  }

  initializePlayers(matchId, playerIds) {
    if (!validMatchId(matchId) || !Array.isArray(playerIds) ||
        playerIds.length < MIN_PLAYERS || playerIds.length > MAX_PLAYERS ||
        !playerIds.every(validPlayerId) || new Set(playerIds).size !== playerIds.length) {
      throw new Error("invalid_match_members");
    }

    const existing = this.ctx.storage.sql.exec(
      "SELECT player_id FROM match_players WHERE match_id = ? ORDER BY player_id",
      matchId
    ).toArray().map((row) => row.player_id).sort();
    const expected = playerIds.slice().sort();

    if (existing.length > 0) {
      if (existing.length !== expected.length || existing.some((id, index) => id !== expected[index])) {
        throw new Error("match_members_are_immutable");
      }
      return { initialized: true, playerCount: existing.length };
    }

    this.ctx.storage.transactionSync(() => {
      this.ctx.storage.sql.exec(
        "INSERT OR IGNORE INTO match_status(match_id, closed_at) VALUES(?, NULL)",
        matchId
      );
      for (const playerId of playerIds) {
        this.ctx.storage.sql.exec(
          "INSERT INTO match_players(player_id, match_id, joined_at) VALUES(?, ?, ?)",
          playerId,
          matchId,
          Date.now()
        );
      }
    });
    return { initialized: true, playerCount: playerIds.length };
  }

  async issueTicket(matchId, playerId, ttlSeconds) {
    if (!validMatchId(matchId) || !validPlayerId(playerId)) throw new Error("invalid_ticket_request");
    this.ctx.storage.sql.exec(
      "INSERT OR IGNORE INTO match_status(match_id, closed_at) VALUES(?, NULL)",
      matchId
    );
    const member = this.ctx.storage.sql.exec(
      "SELECT player_id FROM match_players WHERE match_id = ? AND player_id = ?",
      matchId,
      playerId
    ).toArray()[0];
    if (!member) throw new Error("player_not_in_match");
    const roomState = this.ctx.storage.sql.exec(
      "SELECT closed_at FROM match_status WHERE match_id = ?",
      matchId
    ).toArray()[0];
    if (roomState && roomState.closed_at != null) throw new Error("match_closed");

    const ttl = Math.max(30, Math.min(180, Number(ttlSeconds) || JOIN_TICKET_TTL_SECONDS));
    const now = Date.now();
    const expiresAt = now + ttl * 1000;
    const randomBytes = crypto.getRandomValues(new Uint8Array(32));
    const candidateTicket = tokenFromRandomBytes(randomBytes);
    const candidateHash = await sha256Hex(candidateTicket);

    return this.ctx.storage.transactionSync(() => {
      const state = this.ctx.storage.sql.exec(
        "SELECT closed_at FROM match_status WHERE match_id = ?",
        matchId
      ).toArray()[0];
      if (state && state.closed_at != null) throw new Error("match_closed");
      this.ctx.storage.sql.exec(
        "DELETE FROM join_tickets WHERE match_id = ? AND player_id = ? AND consumed_at IS NULL AND expires_at <= ?",
        matchId,
        playerId,
        now
      );
      const existing = this.ctx.storage.sql.exec(
        "SELECT ticket_value, expires_at FROM join_tickets " +
        "WHERE match_id = ? AND player_id = ? AND consumed_at IS NULL AND expires_at > ? " +
        "ORDER BY expires_at DESC LIMIT 1",
        matchId,
        playerId,
        now
      ).toArray()[0];
      if (existing) return { ticket: existing.ticket_value, expiresAt: existing.expires_at };

      this.ctx.storage.sql.exec(
        "INSERT INTO join_tickets(ticket_hash, ticket_value, player_id, match_id, expires_at, consumed_at) " +
        "VALUES(?, ?, ?, ?, ?, NULL)",
        candidateHash,
        candidateTicket,
        playerId,
        matchId,
        expiresAt
      );
      return { ticket: candidateTicket, expiresAt };
    });
  }

  isCurrentServerLeaseHash(matchId, leaseHash) {
    const assignment = this.ctx.storage.sql.exec(
      "SELECT token_hash FROM server_assignments WHERE match_id = ?",
      matchId
    ).toArray()[0];
    return Boolean(assignment && constantTimeEqual(assignment.token_hash, leaseHash));
  }

  async consumeTicket(matchId, ticket, leaseToken) {
    if (!validMatchId(matchId) || typeof ticket !== "string" || ticket.length < 32 || ticket.length > 128) {
      return { approved: false, reason: "invalid_ticket" };
    }
    if (!validServerLeaseToken(leaseToken)) throw new Error("invalid_server_lease");

    const hash = await sha256Hex(ticket);
    const leaseHash = await sha256Hex(leaseToken);
    if (!this.isCurrentServerLeaseHash(matchId, leaseHash)) {
      throw new Error("invalid_server_lease");
    }
    const now = Date.now();
    const row = this.ctx.storage.sql.exec(
      "UPDATE join_tickets SET consumed_at = ? " +
      "WHERE ticket_hash = ? AND match_id = ? AND expires_at > ? AND consumed_at IS NULL " +
      "AND EXISTS (SELECT 1 FROM match_status WHERE match_status.match_id = ? AND match_status.closed_at IS NULL) " +
      "AND EXISTS (SELECT 1 FROM server_assignments WHERE server_assignments.match_id = ? AND server_assignments.token_hash = ?) " +
      "RETURNING player_id, expires_at",
      now, hash, matchId, now, matchId, matchId, leaseHash
    ).toArray()[0];

    if (!row) {
      if (!this.isCurrentServerLeaseHash(matchId, leaseHash)) {
        throw new Error("invalid_server_lease");
      }
      return { approved: false, reason: "expired_or_already_used" };
    }
    return {
      approved: true,
      playerId: row.player_id,
      matchId,
      expiresAt: row.expires_at
    };
  }

  async assignServer(matchId, workerId, leaseToken, claimExpiresAt) {
    if (!validMatchId(matchId) ||
        typeof workerId !== "string" || !/^[A-Za-z0-9._:-]{3,80}$/.test(workerId) ||
        !validServerLeaseToken(leaseToken) || !Number.isFinite(claimExpiresAt)) {
      throw new Error("invalid_server_assignment");
    }

    const tokenHash = await sha256Hex(leaseToken);
    const now = Date.now();
    return this.ctx.storage.transactionSync(() => {
      const matchState = this.ctx.storage.sql.exec(
        "SELECT closed_at FROM match_status WHERE match_id = ?",
        matchId
      ).toArray()[0];
      if (!matchState || matchState.closed_at != null) return { assigned: false, reason: "match_closed" };

      const existing = this.ctx.storage.sql.exec(
        "SELECT worker_id, token_hash, claim_expires_at FROM server_assignments WHERE match_id = ?",
        matchId
      ).toArray()[0];
      if (existing && claimExpiresAt < existing.claim_expires_at) return { assigned: false, reason: "stale_claim" };
      if (existing && claimExpiresAt === existing.claim_expires_at
          && !constantTimeEqual(existing.token_hash, tokenHash)) return { assigned: false, reason: "stale_claim" };

      const tokenChanged = !existing || !constantTimeEqual(existing.token_hash, tokenHash);
      if (tokenChanged) {
        this.ctx.storage.sql.exec(
          "UPDATE server_endpoints SET closed_at = ? WHERE match_id = ? AND closed_at IS NULL",
          now, matchId
        );
        this.ctx.storage.sql.exec(
          "UPDATE join_tickets SET consumed_at = ? WHERE match_id = ? AND consumed_at IS NULL",
          now, matchId
        );
      }
      this.ctx.storage.sql.exec(
        "INSERT INTO server_assignments(match_id, worker_id, token_hash, claim_expires_at, assigned_at) " +
        "VALUES(?, ?, ?, ?, ?) " +
        "ON CONFLICT(match_id) DO UPDATE SET worker_id = excluded.worker_id, token_hash = excluded.token_hash, " +
        "claim_expires_at = excluded.claim_expires_at, assigned_at = excluded.assigned_at",
        matchId, workerId, tokenHash, claimExpiresAt, now
      );
      return { assigned: true, matchId, workerId, claimExpiresAt, rotated: tokenChanged };
    });
  }

  async registerServer(matchId, leaseToken, address, port) {
    if (!validMatchId(matchId) || !validPublicServerAddress(address) ||
        !Number.isInteger(port) || port < 1 || port > 65535) {
      throw new Error("invalid_server_registration");
    }
    if (!validServerLeaseToken(leaseToken)) throw new Error("invalid_server_lease");

    const tokenHash = await sha256Hex(leaseToken);
    const now = Date.now();
    const result = this.ctx.storage.transactionSync(() => {
      const assignment = this.ctx.storage.sql.exec(
        "SELECT token_hash FROM server_assignments WHERE match_id = ?",
        matchId
      ).toArray()[0];
      if (!assignment || !constantTimeEqual(assignment.token_hash, tokenHash)) return null;

      const matchState = this.ctx.storage.sql.exec(
        "SELECT closed_at FROM match_status WHERE match_id = ?",
        matchId
      ).toArray()[0];
      const memberCount = this.ctx.storage.sql.exec(
        "SELECT COUNT(*) AS count FROM match_players WHERE match_id = ?",
        matchId
      ).one().count;
      if (!matchState || matchState.closed_at != null || memberCount < MIN_PLAYERS) {
        throw new Error("match_not_open_for_server");
      }
      this.ctx.storage.sql.exec(
        "INSERT INTO server_endpoints(match_id, address, port, registered_at, heartbeat_at, closed_at) " +
        "VALUES(?, ?, ?, ?, ?, NULL) " +
        "ON CONFLICT(match_id) DO UPDATE SET address = excluded.address, port = excluded.port, " +
        "registered_at = excluded.registered_at, heartbeat_at = excluded.heartbeat_at, closed_at = NULL",
        matchId, address.trim(), port, now, now
      );
      return { registered: true, matchId, address: address.trim(), port, heartbeatAt: now };
    });
    if (!result) throw new Error("invalid_server_lease");
    return result;
  }

  async heartbeatServer(matchId, leaseToken) {
    if (!validMatchId(matchId)) throw new Error("invalid_match_id");
    if (!validServerLeaseToken(leaseToken)) return { healthy: false, matchId, reason: "invalid_lease" };

    const tokenHash = await sha256Hex(leaseToken);
    const now = Date.now();
    return this.ctx.storage.transactionSync(() => {
      const assignment = this.ctx.storage.sql.exec(
        "SELECT token_hash FROM server_assignments WHERE match_id = ?",
        matchId
      ).toArray()[0];
      if (!assignment || !constantTimeEqual(assignment.token_hash, tokenHash)) {
        return { healthy: false, matchId, reason: "lease_mismatch" };
      }
      const row = this.ctx.storage.sql.exec(
        "UPDATE server_endpoints SET heartbeat_at = ? " +
        "WHERE match_id = ? AND closed_at IS NULL " +
        "AND EXISTS (SELECT 1 FROM match_status WHERE match_status.match_id = ? AND match_status.closed_at IS NULL) " +
        "AND EXISTS (SELECT 1 FROM server_assignments WHERE server_assignments.match_id = ? AND server_assignments.token_hash = ?) " +
        "RETURNING address, port",
        now, matchId, matchId, matchId, tokenHash
      ).toArray()[0];
      return row
        ? { healthy: true, matchId, address: row.address, port: row.port, heartbeatAt: now }
        : { healthy: false, matchId, reason: "endpoint_unavailable" };
    });
  }

  getServerEndpointState(matchId) {
    if (!validMatchId(matchId)) return null;
    const now = Date.now();
    const row = this.ctx.storage.sql.exec(
      "SELECT server_endpoints.address, server_endpoints.port, server_endpoints.registered_at, " +
      "server_endpoints.heartbeat_at, server_assignments.token_hash AS lease_token_hash " +
      "FROM server_endpoints JOIN server_assignments " +
      "ON server_assignments.match_id = server_endpoints.match_id " +
      "WHERE server_endpoints.match_id = ? AND server_endpoints.closed_at IS NULL " +
      "AND EXISTS (SELECT 1 FROM match_status WHERE match_status.match_id = ? AND match_status.closed_at IS NULL)",
      matchId, matchId
    ).toArray()[0];
    if (!row) return null;
    const healthy = row.heartbeat_at > now - 30000;
    return {
      registered: true,
      healthy,
      address: row.address,
      port: row.port,
      registeredAt: row.registered_at,
      heartbeatAt: row.heartbeat_at,
      leaseTokenHash: row.lease_token_hash
    };
  }

  getServerEndpoint(matchId) {
    const state = this.getServerEndpointState(matchId);
    return state && state.healthy
      ? { address: state.address, port: state.port, heartbeatAt: state.heartbeatAt }
      : null;
  }

  async closeMatch(matchId, leaseToken) {
    if (!validMatchId(matchId) || !validServerLeaseToken(leaseToken)) {
      throw new Error("invalid_server_lease");
    }
    const leaseHash = await sha256Hex(leaseToken);
    const now = Date.now();
    const result = this.ctx.storage.transactionSync(() => {
      const assignment = this.ctx.storage.sql.exec(
        "SELECT token_hash FROM server_assignments WHERE match_id = ?",
        matchId
      ).toArray()[0];
      if (!assignment || !constantTimeEqual(assignment.token_hash, leaseHash)) return null;

      const matchState = this.ctx.storage.sql.exec(
        "SELECT closed_at FROM match_status WHERE match_id = ?",
        matchId
      ).toArray()[0];
      if (!matchState) return null;
      if (matchState.closed_at != null) {
        return { closed: true, matchId, closedAt: matchState.closed_at, alreadyClosed: true };
      }

      this.ctx.storage.sql.exec(
        "UPDATE match_status SET closed_at = ? WHERE match_id = ? AND closed_at IS NULL",
        now, matchId
      );
      this.ctx.storage.sql.exec(
        "UPDATE join_tickets SET consumed_at = ? WHERE match_id = ? AND consumed_at IS NULL",
        now, matchId
      );
      this.ctx.storage.sql.exec(
        "UPDATE server_endpoints SET closed_at = ? WHERE match_id = ? AND closed_at IS NULL",
        now, matchId
      );
      return { closed: true, matchId, closedAt: now };
    });
    if (!result) throw new Error("invalid_server_lease");
    return result;
  }
}

export default {
  async fetch(request, env) {
    const url = new URL(request.url);
    const path = url.pathname;
    const method = request.method.toUpperCase();

    if (path === "/health" && method === "GET") {
      return json({ service: "ar-strike-matchmaking", status: "ok", version: 1 }, 200);
    }



    const authenticatedQueueRoute = path.match(/^\/v1\/queue\/([^/]+)\/([^/]+)\/(join|leave|status)$/);
    if (authenticatedQueueRoute) {
      const route = parseRegionMode(decodeURIComponent(authenticatedQueueRoute[1]), decodeURIComponent(authenticatedQueueRoute[2]));
      if (!route) return json({ error: "unsupported_region_or_mode" }, 400);

      const token = getBearerToken(request);
      const identity = await verifyUnityIdToken(token, env);
      if (identity.configurationMissing) {
        return json({ error: "unity_auth_not_configured" }, 503);
      }
      if (identity.verificationUnavailable) {
        return json({ error: "identity_verification_unavailable" }, 503);
      }
      if (!identity.ok) return json({ error: "invalid_or_expired_identity_token" }, 401);

      const queue = env.MATCH_QUEUES.getByName(route.region + ":" + route.mode);
      try {
        let status;
        if (authenticatedQueueRoute[3] === "join" && method === "POST") {
          await readJson(request);
          status = await queue.enqueue(identity.playerId);
        } else if (authenticatedQueueRoute[3] === "status" && method === "GET") {
          status = await queue.getStatus(identity.playerId);
        } else if (authenticatedQueueRoute[3] === "leave" && method === "POST") {
          status = await queue.leave(identity.playerId);
        } else {
          return json({ error: "method_not_allowed" }, 405);
        }

        if (status.state !== "matched") {
          return json({ ...status, playerId: identity.playerId }, 200);
        }

        const endpoint = await env.MATCH_ROOMS.getByName(status.matchId).getServerEndpoint(status.matchId);
        if (!endpoint) {
          return json({
            state: "matched_waiting_for_server",
            playerId: identity.playerId,
            matchId: status.matchId,
            playerCount: status.playerCount
          }, 202);
        }

        const ticket = await env.MATCH_ROOMS.getByName(status.matchId)
          .issueTicket(status.matchId, identity.playerId, JOIN_TICKET_TTL_SECONDS);
        return json({
          state: "ready",
          playerId: identity.playerId,
          matchId: status.matchId,
          playerCount: status.playerCount,
          serverAddress: endpoint.address,
          serverPort: endpoint.port,
          joinTicket: ticket.ticket,
          ticketExpiresAt: ticket.expiresAt
        }, 200);
      } catch (error) {
        const message = error && error.message ? error.message : "internal_error";
        const code = message === "invalid_player_id" ? 400 : 500;
        return json({ error: code === 400 ? message : "matchmaking_internal_error" }, code);
      }
    }




    const nextMatchRoute = path.match(/^\/internal\/servers\/next-match$/);
    if (nextMatchRoute && method === "GET") {
      if (!hasBearer(request, env.MATCHMAKING_SERVICE_TOKEN)) {
        return json({ error: "unauthorized" }, 401);
      }
      const route = parseRegionMode(url.searchParams.get("region") || "eu", url.searchParams.get("mode") || "core-breach");
      if (!route) return json({ error: "unsupported_region_or_mode" }, 400);
      const queue = env.MATCH_QUEUES.getByName(route.region + ":" + route.mode);
      const workerId = url.searchParams.get("workerId");
      if (!workerId || !/^[A-Za-z0-9._:-]{3,80}$/.test(workerId)) {
        return json({ error: "valid_worker_id_required" }, 400);
      }
      const pending = await queue.getNextUnassignedMatch(workerId);
      return pending ? json(pending, 200) : json({ state: "no_pending_match" }, 200);
    }

    const serverRegistrationRoute = path.match(/^\/internal\/servers\/(register|heartbeat)$/);
    if (serverRegistrationRoute && method === "POST") {
      if (!hasBearer(request, env.GAME_SERVER_SERVICE_TOKEN)) {
        return json({ error: "unauthorized" }, 401);
      }
      try {
        const body = await readJson(request);
        if (!validMatchId(body.matchId)) return json({ error: "invalid_match_id" }, 400);
        const room = env.MATCH_ROOMS.getByName(body.matchId);
        if (serverRegistrationRoute[1] === "register") {
          const port = Number(body.port);
          if (!validPublicServerAddress(body.address) || !Number.isInteger(port) || port < 1 || port > 65535) {
            return json({ error: "invalid_server_endpoint" }, 400);
          }
          if (!validServerLeaseToken(body.leaseToken)) return json({ error: "server_lease_required" }, 400);
          return json(await room.registerServer(body.matchId, body.leaseToken, body.address, port), 200);
        }
        if (!validServerLeaseToken(body.leaseToken)) return json({ error: "server_lease_required" }, 400);
        const heartbeat = await room.heartbeatServer(body.matchId, body.leaseToken);
        return heartbeat.healthy ? json(heartbeat, 200) : json(heartbeat, 409);
      } catch (error) {
        const message = error && error.message ? error.message : "server_registration_failed";
        if (message === "invalid_server_lease" || message === "invalid_server_assignment") {
          return json({ error: "server_lease_rejected" }, 409);
        }
        const code = message === "invalid_server_registration" ? 400 : 409;
        return json({ error: code === 400 ? message : "server_registration_rejected" }, code);
      }
    }

    if (path === "/internal/tickets/consume" && method === "POST") {
      if (!hasBearer(request, env.GAME_SERVER_SERVICE_TOKEN)) {
        return json({ error: "unauthorized" }, 401);
      }
      try {
        const body = await readJson(request);
        if (!validMatchId(body.matchId) || typeof body.ticket !== "string"
            || !validServerLeaseToken(body.leaseToken)) {
          return json({ error: "invalid_request" }, 400);
        }
        const result = await env.MATCH_ROOMS.getByName(body.matchId)
          .consumeTicket(body.matchId, body.ticket, body.leaseToken);
        if (!result.approved) return json(result, 401);
        return json(result, 200);
      } catch (error) {
        if (error && error.message === "invalid_server_lease") {
          return json({ error: "server_lease_rejected" }, 409);
        }
        const code = error && error.message === "request_too_large" ? 413 : 400;
        return json({ error: "ticket_validation_failed", detail: code === 413 ? "request_too_large" : "invalid_request" }, code);
      }
    }

    const queueRoute = path.match(/^\/internal\/queue\/([^/]+)\/([^/]+)\/(join|leave|status)$/);
    if (queueRoute) {
      if (!hasBearer(request, env.MATCHMAKING_SERVICE_TOKEN)) {
        return json({ error: "unauthorized" }, 401);
      }
      const route = parseRegionMode(decodeURIComponent(queueRoute[1]), decodeURIComponent(queueRoute[2]));
      if (!route) return json({ error: "unsupported_region_or_mode" }, 400);
      const queue = env.MATCH_QUEUES.getByName(route.region + ":" + route.mode);
      try {
        let playerId;
        let status;
        if (queueRoute[3] === "status" && method === "GET") {
          playerId = url.searchParams.get("playerId");
          status = await queue.getStatus(playerId);
        } else if (queueRoute[3] === "join" && method === "POST") {
          const body = await readJson(request);
          playerId = body.playerId;
          status = await queue.enqueue(playerId);
        } else if (queueRoute[3] === "leave" && method === "POST") {
          const body = await readJson(request);
          playerId = body.playerId;
          status = await queue.leave(playerId);
        } else {
          return json({ error: "method_not_allowed" }, 405);
        }

        if (status.state !== "matched") return json(status, 200);
        const endpoint = await env.MATCH_ROOMS.getByName(status.matchId).getServerEndpoint(status.matchId);
        if (!endpoint) {
          return json({
            state: "matched_waiting_for_server",
            playerId,
            matchId: status.matchId,
            playerCount: status.playerCount
          }, 202);
        }

        const ticket = await env.MATCH_ROOMS.getByName(status.matchId)
          .issueTicket(status.matchId, playerId, JOIN_TICKET_TTL_SECONDS);
        return json({
          state: "ready",
          playerId,
          matchId: status.matchId,
          playerCount: status.playerCount,
          serverAddress: endpoint.address,
          serverPort: endpoint.port,
          joinTicket: ticket.ticket,
          ticketExpiresAt: ticket.expiresAt
        }, 200);
      } catch (error) {
        const message = error && error.message ? error.message : "internal_error";
        const code = message === "invalid_player_id" ? 400 : 500;
        return json({ error: code === 400 ? message : "matchmaking_internal_error" }, code);
      }
    }

    const closeRoute = path.match(/^\/internal\/matches\/([^/]+)\/close$/);
    if (closeRoute && method === "POST") {
      if (!hasBearer(request, env.GAME_SERVER_SERVICE_TOKEN)) {
        return json({ error: "unauthorized" }, 401);
      }
      const matchId = decodeURIComponent(closeRoute[1]);
      if (!validMatchId(matchId)) return json({ error: "invalid_match_id" }, 400);
      const route = parseRegionMode(url.searchParams.get("region") || "eu", url.searchParams.get("mode") || "core-breach");
      if (!route) return json({ error: "unsupported_region_or_mode" }, 400);
      try {
        const body = await readJson(request);
        if (body.matchId !== matchId || !validServerLeaseToken(body.leaseToken)) {
          return json({ error: "invalid_server_lease" }, 409);
        }
        const roomResult = await env.MATCH_ROOMS.getByName(matchId)
          .closeMatch(matchId, body.leaseToken);
        const queueResult = await env.MATCH_QUEUES.getByName(route.region + ":" + route.mode).releaseMatch(matchId);
        return json({ closed: true, matchId, room: roomResult, queue: queueResult }, 200);
      } catch (error) {
        if (error && error.message === "invalid_server_lease") {
          return json({ error: "server_lease_rejected" }, 409);
        }
        const code = error && error.message === "request_too_large" ? 413 : 400;
        return json({ error: "match_close_rejected" }, code);
      }
    }

    return json({ error: "not_found" }, 404);
  }
};
