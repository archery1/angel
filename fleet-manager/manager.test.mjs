import test from "node:test";
import assert from "node:assert/strict";
import {
  buildServerEnvironment,
  containerName,
  encodeEnvFile,
  isValidPublicHost,
  leaseFingerprint,
  parseConfig,
  parseMatchAssignment
} from "./lib.mjs";

const TOKEN = "A".repeat(43);

function sampleEnv(overrides = {}) {
  return {
    MATCHMAKING_SERVICE_TOKEN: "match-manager-secret",
    ARSTRIKE_GAME_SERVER_TOKEN: "dedicated-server-secret",
    FLEET_WORKER_ID: "fleet-eu-main",
    FLEET_REGION: "eu",
    PUBLIC_GAME_HOST: "game.example.net",
    GAME_SERVER_IMAGE: "registry.example.net/arstrike/server:latest",
    ...overrides
  };
}

test("fleet configuration validates required credentials, region and UDP port range", () => {
  const config = parseConfig(sampleEnv());
  assert.equal(config.region, "eu");
  assert.equal(config.portMin, 22000);
  assert.equal(config.portMax, 22999);
  assert.throws(() => parseConfig(sampleEnv({ FLEET_REGION: "moon" })), /FLEET_REGION/);
  assert.throws(() => parseConfig(sampleEnv({ PUBLIC_GAME_HOST: "http://localhost" })), /PUBLIC_GAME_HOST/);
  assert.throws(() => parseConfig(sampleEnv({ UDP_PORT_MIN: "bad" })), /UDP_PORT_MIN/);
});

test("public host rejects local, URL, path and whitespace values", () => {
  assert.equal(isValidPublicHost("game.example.net"), true);
  assert.equal(isValidPublicHost("203.0.113.10"), true);
  assert.equal(isValidPublicHost("localhost"), false);
  assert.equal(isValidPublicHost("192.168.1.4"), false);
  assert.equal(isValidPublicHost("https://game.example.net"), false);
  assert.equal(isValidPublicHost("game.example.net/path"), false);
  assert.equal(isValidPublicHost("2001:db8::1"), false);
});

test("allocator response is constrained to a valid match and this worker's lease", () => {
  const match = parseMatchAssignment({
    state: "pending_server",
    matchId: "12345678-1234-4234-8234-123456789abc",
    playerCount: 6,
    claimWorkerId: "fleet-eu-main",
    claimExpiresAt: Date.now() + 45000,
    serverLeaseToken: TOKEN
  }, "fleet-eu-main");
  assert.equal(match.playerCount, 6);
  assert.equal(match.serverLeaseToken, TOKEN);
  assert.equal(parseMatchAssignment({ state: "no_pending_match" }, "fleet-eu-main"), null);

  assert.throws(() => parseMatchAssignment({
    state: "pending_server",
    matchId: "match-12345678",
    playerCount: 2,
    claimWorkerId: "other-worker",
    claimExpiresAt: Date.now() + 45000,
    serverLeaseToken: TOKEN
  }, "fleet-eu-main"), /different fleet worker/);
  assert.throws(() => parseMatchAssignment({
    state: "pending_server",
    matchId: "match-12345678",
    playerCount: 2,
    claimWorkerId: "fleet-eu-main",
    claimExpiresAt: Date.now() + 45000,
    serverLeaseToken: "short"
  }, "fleet-eu-main"), /lease token/);
});

test("lease fingerprints are stable and never expose the original token", () => {
  const first = leaseFingerprint(TOKEN);
  const second = leaseFingerprint(TOKEN);
  assert.equal(first, second);
  assert.equal(first.length, 64);
  assert.notEqual(first, TOKEN);
  assert.notEqual(first, leaseFingerprint("B".repeat(43)));
});

test("container names are safe for Docker and unique enough for match IDs", () => {
  assert.equal(containerName("AR STRIKE", "match-12345678"), "ar-strike-match-12345678");
  assert.throws(() => containerName("arstrike", "bad/id"), /Invalid match ID/);
});

test("server environment contains the per-match lease but not the fleet-manager credential", () => {
  const config = parseConfig(sampleEnv());
  const assignment = {
    matchId: "12345678-1234-4234-8234-123456789abc",
    serverLeaseToken: TOKEN
  };
  const env = buildServerEnvironment(config, assignment, 22444);
  assert.equal(env.ARSTRIKE_SERVER_LEASE_TOKEN, TOKEN);
  assert.equal(env.ARSTRIKE_GAME_SERVER_TOKEN, "dedicated-server-secret");
  assert.equal("MATCHMAKING_SERVICE_TOKEN" in env, false);
  assert.equal(env.ARSTRIKE_PUBLIC_PORT, "22444");
});

test("Docker env file rejects newlines so secrets cannot add extra entries", () => {
  assert.equal(encodeEnvFile({ HELLO: "world" }), "HELLO=world\n");
  assert.throws(() => encodeEnvFile({ SECRET: "first\nSECOND=bad" }), /Unsafe/);
});
