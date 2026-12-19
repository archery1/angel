import { createHash } from "node:crypto";

const TOKEN_PATTERN = /^[A-Za-z0-9_-]{32,128}$/;
const IDENTIFIER_PATTERN = /^[A-Za-z0-9._:-]{3,80}$/;

function readInteger(env, key, fallback, min, max) {
  const raw = env[key];
  const value = raw == null || raw === "" ? fallback : Number(raw);
  if (!Number.isInteger(value) || value < min || value > max) {
    throw new Error(`Invalid ${key}: expected an integer from ${min} to ${max}.`);
  }
  return value;
}

function readRequired(env, key) {
  const value = String(env[key] || "").trim();
  if (!value || /[\r\n\0]/.test(value)) {
    throw new Error(`Missing or invalid required environment variable: ${key}.`);
  }
  return value;
}

export function isValidPublicHost(value) {
  if (typeof value !== "string") return false;
  const host = value.trim();
  if (!host || host.length > 253 || /[\s\r\n/\\]/.test(host) ||
      host.includes("://") || host === "localhost" || host === "0.0.0.0" ||
      host === "::1" || /^127\./.test(host) || /^10\./.test(host) ||
      /^192\.168\./.test(host) || /^169\.254\./.test(host) ||
      /^172\.(1[6-9]|2\d|3[01])\./.test(host)) return false;
  return /^[A-Za-z0-9.:-]+$/.test(host);
}

export function parseConfig(env = process.env) {
  const region = String(env.FLEET_REGION || "eu").trim().toLowerCase();
  if (!["eu", "us", "asia"].includes(region)) {
    throw new Error("FLEET_REGION must be eu, us, or asia.");
  }

  const publicHost = readRequired(env, "PUBLIC_GAME_HOST");
  if (!isValidPublicHost(publicHost)) {
    throw new Error("PUBLIC_GAME_HOST must be a public DNS name or IP without a scheme or path.");
  }

  const workerUrl = String(
    env.ARSTRIKE_MATCHMAKING_URL || "https://ar-strike-matchmaking.zojajiali4.workers.dev"
  ).trim().replace(/\/+$/, "");
  let parsedWorkerUrl;
  try {
    parsedWorkerUrl = new URL(workerUrl);
  } catch {
    throw new Error("ARSTRIKE_MATCHMAKING_URL must be an absolute HTTPS URL.");
  }
  if (parsedWorkerUrl.protocol !== "https:") {
    throw new Error("ARSTRIKE_MATCHMAKING_URL must use HTTPS.");
  }

  const workerId = String(env.FLEET_WORKER_ID || "").trim();
  if (!IDENTIFIER_PATTERN.test(workerId)) {
    throw new Error("FLEET_WORKER_ID must be 3–80 characters and remain stable across restarts.");
  }

  const portMin = readInteger(env, "UDP_PORT_MIN", 22000, 1024, 65535);
  const portMax = readInteger(env, "UDP_PORT_MAX", 22999, 1024, 65535);
  if (portMax < portMin || portMax - portMin > 10000) {
    throw new Error("UDP_PORT_MAX must be greater than or equal to UDP_PORT_MIN, with a range no larger than 10001 ports.");
  }

  return Object.freeze({
    matchmakingUrl: workerUrl,
    matchmakingServiceToken: readRequired(env, "MATCHMAKING_SERVICE_TOKEN"),
    gameServerServiceToken: readRequired(env, "ARSTRIKE_GAME_SERVER_TOKEN"),
    workerId,
    region,
    publicHost,
    gameServerImage: readRequired(env, "GAME_SERVER_IMAGE"),
    dockerBin: String(env.DOCKER_BIN || "docker").trim() || "docker",
    containerPrefix: String(env.FLEET_CONTAINER_PREFIX || "arstrike").trim().toLowerCase(),
    portMin,
    portMax,
    listenPort: readInteger(env, "GAME_SERVER_LISTEN_PORT", 7777, 1, 65535),
    maxContainers: readInteger(env, "MAX_SERVER_CONTAINERS", 8, 1, 128),
    pollIntervalMs: readInteger(env, "POLL_INTERVAL_MS", 2500, 1000, 60000),
    requestTimeoutMs: readInteger(env, "REQUEST_TIMEOUT_MS", 10000, 1000, 60000),
    pruneIntervalMs: readInteger(env, "PRUNE_INTERVAL_MS", 300000, 30000, 3600000)
  });
}

export function parseMatchAssignment(payload, expectedWorkerId) {
  if (!payload || typeof payload !== "object" || Array.isArray(payload)) {
    throw new Error("Allocator returned an invalid response.");
  }

  if (payload.state === "no_pending_match") return null;
  if (payload.state !== "pending_server") {
    throw new Error("Allocator returned an unsupported state.");
  }

  if (typeof payload.matchId !== "string" ||
      !/^[A-Za-z0-9._:-]{8,80}$/.test(payload.matchId)) {
    throw new Error("Allocator returned an invalid match ID.");
  }
  if (typeof payload.claimWorkerId !== "string" ||
      payload.claimWorkerId !== expectedWorkerId) {
    throw new Error("Allocator returned a claim owned by a different fleet worker.");
  }
  if (typeof payload.serverLeaseToken !== "string" ||
      !TOKEN_PATTERN.test(payload.serverLeaseToken)) {
    throw new Error("Allocator returned an invalid server lease token.");
  }
  if (!Number.isInteger(payload.playerCount) ||
      payload.playerCount < 2 || payload.playerCount > 8) {
    throw new Error("Allocator returned an invalid player count.");
  }
  if (!Number.isFinite(payload.claimExpiresAt) ||
      payload.claimExpiresAt <= Date.now()) {
    throw new Error("Allocator returned an expired server lease.");
  }

  return Object.freeze({
    matchId: payload.matchId,
    playerCount: payload.playerCount,
    claimExpiresAt: payload.claimExpiresAt,
    workerId: payload.claimWorkerId,
    serverLeaseToken: payload.serverLeaseToken
  });
}

export function leaseFingerprint(token) {
  if (typeof token !== "string" || !TOKEN_PATTERN.test(token)) {
    throw new Error("Invalid server lease token.");
  }
  return createHash("sha256").update(token, "utf8").digest("hex");
}

export function containerName(prefix, matchId) {
  const safePrefix = String(prefix || "arstrike")
    .toLowerCase().replace(/[^a-z0-9_.-]/g, "-").slice(0, 24) || "arstrike";
  const safeMatchId = String(matchId)
    .replace(/[^A-Za-z0-9_.-]/g, "-").slice(0, 52);
  if (!/^[A-Za-z0-9._-]{8,52}$/.test(safeMatchId)) {
    throw new Error("Invalid match ID for a Docker container name.");
  }
  return `${safePrefix}-${safeMatchId}`;
}

export function buildServerEnvironment(config, assignment, publicPort) {
  if (!Number.isInteger(publicPort) || publicPort < config.portMin || publicPort > config.portMax) {
    throw new Error("Selected public UDP port is outside the configured fleet range.");
  }

  return {
    ARSTRIKE_MATCHMAKING_URL: config.matchmakingUrl,
    ARSTRIKE_GAME_SERVER_TOKEN: config.gameServerServiceToken,
    ARSTRIKE_SERVER_LEASE_TOKEN: assignment.serverLeaseToken,
    ARSTRIKE_MATCH_ID: assignment.matchId,
    ARSTRIKE_PUBLIC_ADDRESS: config.publicHost,
    ARSTRIKE_PUBLIC_PORT: String(publicPort),
    ARSTRIKE_REGION: config.region
  };
}

export function encodeEnvFile(environment) {
  const lines = [];
  for (const [key, value] of Object.entries(environment)) {
    if (!/^[A-Z][A-Z0-9_]*$/.test(key) ||
        typeof value !== "string" || /[\r\n\0]/.test(value)) {
      throw new Error("Unsafe Docker environment-file value.");
    }
    lines.push(`${key}=${value}`);
  }
  return lines.join("\n") + "\n";
}

export function sleep(milliseconds, signal) {
  return new Promise((resolve) => {
    if (signal?.aborted) return resolve();
    const timer = setTimeout(done, milliseconds);
    function done() {
      signal?.removeEventListener("abort", done);
      resolve();
    }
    signal?.addEventListener("abort", () => {
      clearTimeout(timer);
      done();
    }, { once: true });
  });
}
