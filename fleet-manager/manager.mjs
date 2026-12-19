import { spawnSync } from "node:child_process";
import { mkdtemp, writeFile, rm } from "node:fs/promises";
import { tmpdir } from "node:os";
import { join } from "node:path";
import { pathToFileURL } from "node:url";
import {
  buildServerEnvironment,
  containerName,
  encodeEnvFile,
  leaseFingerprint,
  parseConfig,
  parseMatchAssignment,
  sleep
} from "./lib.mjs";

const MANAGED_LABEL = "com.arstrike.managed";
const MATCH_LABEL = "com.arstrike.match-id";
const LEASE_LABEL = "com.arstrike.lease-sha256";
const REGION_LABEL = "com.arstrike.region";
const WORKER_LABEL = "com.arstrike.worker-id";

function docker(config, args, { allowFailure = false } = {}) {
  const result = spawnSync(config.dockerBin, args, {
    encoding: "utf8",
    windowsHide: true,
    maxBuffer: 8 * 1024 * 1024,
    timeout: 120000
  });

  if (result.error) {
    throw new Error("Could not execute the Docker CLI. Confirm Docker is installed and available to this service.");
  }
  if (result.status !== 0 && !allowFailure) {
    const command = args[0] || "command";
    const detail = String(result.stderr || "").toLowerCase();
    const error = new Error(`Docker ${command} failed (exit ${result.status ?? "unknown"}).`);
    error.dockerDetail = detail;
    throw error;
  }
  return {
    ok: result.status === 0,
    stdout: String(result.stdout || "").trim(),
    stderr: String(result.stderr || "").trim()
  };
}

function listManagedContainers(config, matchId) {
  const args = [
    "container", "ls", "--all", "--quiet",
    "--filter", `label=${MANAGED_LABEL}=true`,
    "--filter", `label=${MATCH_LABEL}=${matchId}`
  ];
  const result = docker(config, args);
  return result.stdout ? result.stdout.split(/\r?\n/).map((id) => id.trim()).filter(Boolean) : [];
}

function inspectContainer(config, id) {
  const labelsResult = docker(config, [
    "container", "inspect", "--format", "{{json .Config.Labels}}", id
  ]);
  let labels;
  try {
    labels = JSON.parse(labelsResult.stdout);
  } catch {
    throw new Error("Docker returned invalid container-label metadata.");
  }
  const stateResult = docker(config, [
    "container", "inspect", "--format", "{{.State.Running}}", id
  ]);
  return { labels: labels || {}, running: stateResult.stdout === "true" };
}

function stopAndRemove(config, id) {
  docker(config, ["container", "stop", "--time", "3", id], { allowFailure: true });
  docker(config, ["container", "rm", "--force", id], { allowFailure: true });
}

function runningManagedCount(config) {
  const result = docker(config, [
    "container", "ls", "--quiet",
    "--filter", `label=${MANAGED_LABEL}=true`,
    "--filter", "status=running"
  ]);
  return result.stdout ? result.stdout.split(/\r?\n/).filter(Boolean).length : 0;
}

async function createEnvFile(environment) {
  const folder = await mkdtemp(join(tmpdir(), "arstrike-fleet-"));
  const file = join(folder, "server.env");
  try {
    await writeFile(file, encodeEnvFile(environment), { encoding: "utf8", mode: 0o600, flag: "wx" });
    return {
      file,
      async cleanup() {
        await rm(folder, { recursive: true, force: true });
      }
    };
  } catch (error) {
    await rm(folder, { recursive: true, force: true });
    throw error;
  }
}

function tryStartOnPort(config, assignment, leaseHash, port) {
  const name = containerName(config.containerPrefix, assignment.matchId);
  const environment = buildServerEnvironment(config, assignment, port);
  return createEnvFile(environment).then(async (envFile) => {
    let containerId = "";
    try {
      const labels = [
        "--label", `${MANAGED_LABEL}=true`,
        "--label", `${MATCH_LABEL}=${assignment.matchId}`,
        "--label", `${LEASE_LABEL}=${leaseHash}`,
        "--label", `${REGION_LABEL}=${config.region}`,
        "--label", `${WORKER_LABEL}=${config.workerId}`
      ];
      const created = docker(config, [
        "container", "create",
        "--name", name,
        "--restart", "no",
        ...labels,
        "--publish", `0.0.0.0:${port}:${config.listenPort}/udp`,
        "--env-file", envFile.file,
        config.gameServerImage,
        "--ar-server",
        `--ar-match-id=${assignment.matchId}`,
        `--ar-port=${config.listenPort}`
      ]);
      containerId = created.stdout;
      if (!containerId) throw new Error("Docker did not return a container ID.");

      const started = docker(config, ["container", "start", containerId], { allowFailure: true });
      if (!started.ok) {
        const detail = started.stderr.toLowerCase();
        stopAndRemove(config, containerId);
        containerId = "";
        if (detail.includes("port is already allocated") ||
            detail.includes("address already in use") ||
            detail.includes("failed to bind")) {
          return { started: false, portConflict: true };
        }
        throw new Error("Docker could not start the Unity server container. Check the image entrypoint and host logs.");
      }

      return { started: true, containerId, name, port };
    } finally {
      await envFile.cleanup();
    }
  });
}

async function provisionAssignment(config, assignment, logger = console) {
  const hash = leaseFingerprint(assignment.serverLeaseToken);
  const existingIds = listManagedContainers(config, assignment.matchId);

  for (const id of existingIds) {
    const info = inspectContainer(config, id);
    if (info.labels[LEASE_LABEL] === hash && info.running) {
      logger.info?.(`Match ${assignment.matchId}: server container already running; no duplicate created.`);
      return { state: "already_running", containerId: id };
    }

    if (info.labels[LEASE_LABEL] === hash && !info.running) {
      const restarted = docker(config, ["container", "start", id], { allowFailure: true });
      if (restarted.ok) {
        logger.info?.(`Match ${assignment.matchId}: restarting the existing server container.`);
        return { state: "restarted", containerId: id };
      }
    }
    stopAndRemove(config, id);
  }

  if (runningManagedCount(config) >= config.maxContainers) {
    logger.warn?.(`Match ${assignment.matchId}: fleet capacity reached; claim will be renewed on the next poll.`);
    return { state: "capacity_full" };
  }

  const name = containerName(config.containerPrefix, assignment.matchId);
  let lastPortConflict = false;
  for (let port = config.portMin; port <= config.portMax; port++) {
    const result = await tryStartOnPort(config, assignment, hash, port);
    if (result.started) {
      logger.info?.(`Match ${assignment.matchId}: Unity UDP server started on ${config.publicHost}:${port}.`);
      return { state: "started", ...result };
    }
    lastPortConflict = true;
  }

  if (lastPortConflict) {
    throw new Error(`No available UDP host port in configured range ${config.portMin}-${config.portMax}.`);
  }
  throw new Error(`Could not provision server container ${name}.`);
}

async function requestNextAssignment(config, fetchImpl = fetch) {
  const url = new URL("/internal/servers/next-match", config.matchmakingUrl);
  url.searchParams.set("region", config.region);
  url.searchParams.set("mode", "core-breach");
  url.searchParams.set("workerId", config.workerId);

  let response;
  try {
    response = await fetchImpl(url, {
      method: "GET",
      headers: {
        "authorization": `Bearer ${config.matchmakingServiceToken}`,
        "accept": "application/json",
        "cache-control": "no-store"
      },
      signal: AbortSignal.timeout(config.requestTimeoutMs)
    });
  } catch {
    throw new Error("Matchmaking Worker request failed or timed out.");
  }

  if (response.status === 401 || response.status === 403) {
    const error = new Error("Matchmaking Worker rejected MATCHMAKING_SERVICE_TOKEN.");
    error.fatal = true;
    throw error;
  }
  if (!response.ok) {
    throw new Error(`Matchmaking Worker returned HTTP ${response.status}.`);
  }

  let payload;
  try {
    payload = await response.json();
  } catch {
    throw new Error("Matchmaking Worker returned invalid JSON.");
  }
  return parseMatchAssignment(payload, config.workerId);
}

async function pruneStoppedManagedContainers(config, logger = console) {
  const result = docker(config, [
    "container", "prune", "--force",
    "--filter", `label=${MANAGED_LABEL}=true`
  ], { allowFailure: true });
  if (!result.ok) logger.warn?.("Docker could not prune stopped AR STRIKE containers.");
}

export async function runFleet(config, options = {}) {
  const fetchImpl = options.fetchImpl || fetch;
  const logger = options.logger || console;
  const wait = options.sleep || sleep;
  const signal = options.signal;
  let nextPruneAt = 0;
  let failureDelay = config.pollIntervalMs;

  logger.info?.(`AR STRIKE fleet manager online: region=${config.region}, workerId=${config.workerId}.`);

  while (!signal?.aborted) {
    try {
      const assignment = await requestNextAssignment(config, fetchImpl);
      if (assignment) {
        await provisionAssignment(config, assignment, logger);
      }

      failureDelay = config.pollIntervalMs;
      const now = Date.now();
      if (now >= nextPruneAt) {
        await pruneStoppedManagedContainers(config, logger);
        nextPruneAt = now + config.pruneIntervalMs;
      }
    } catch (error) {
      logger.error?.(error.message || "Fleet manager operation failed.");
      if (error.fatal) throw error;
      failureDelay = Math.min(config.pruneIntervalMs, Math.max(config.pollIntervalMs, failureDelay * 2));
    }

    await wait(failureDelay, signal);
  }
}

async function main() {
  const config = parseConfig(process.env);
  const controller = new AbortController();
  const shutdown = () => controller.abort();
  process.once("SIGINT", shutdown);
  process.once("SIGTERM", shutdown);

  try {
    await runFleet(config, { signal: controller.signal });
  } finally {
    process.off("SIGINT", shutdown);
    process.off("SIGTERM", shutdown);
  }
}

if (process.argv[1] && import.meta.url === pathToFileURL(process.argv[1]).href) {
  main().catch((error) => {
    console.error(error.message || "AR STRIKE fleet manager stopped.");
    process.exitCode = 1;
  });
}
