import Redis from "ioredis";

import { decryptAuthCode } from "../crypto/aesProtector.js";
import { downloadDemoArchive, ExpiredReplayError } from "../steam/demoDownloader.js";
import { collectNewShareCodes } from "../steam/webApiClient.js";
import { sendBackendCallback } from "./backendCallback.js";

const REPLAY_STATUS_EXPIRED = 3;
const REPLAY_STATUS_FAILED = 4;
const SOURCE_TYPE_STEAM_GC = 1;

export function createThrottleGate(minIntervalMs = 1500, sleepFn = (ms) => new Promise((r) => setTimeout(r, ms))) {
  let lastRunAt = 0;

  return async function waitTurn(nowFn = Date.now) {
    const now = nowFn();
    const elapsed = now - lastRunAt;
    if (lastRunAt > 0 && elapsed < minIntervalMs) {
      await sleepFn(minIntervalMs - elapsed);
    }
    lastRunAt = nowFn();
  };
}

export async function processGcResolveJob(rawJson, deps) {
  const {
    config,
    gcClient,
    pushDemoParse,
    callbackFn = sendBackendCallback,
    collectCodesFn = collectNewShareCodes,
    downloadFn = downloadDemoArchive,
    waitThrottle = async () => {},
  } = deps;

  const message = typeof rawJson === "string" ? JSON.parse(rawJson) : rawJson;
  const { jobId, userId, steamId64, authCodeEnc, knownSharecode } = message;

  try {
    const authCode = decryptAuthCode(authCodeEnc, config.aesKeyRaw);

    await waitThrottle();
    let shareCodes = [];
    if (knownSharecode) {
      shareCodes = await collectCodesFn({
        apiKey: config.steamWebApiKey,
        steamId64,
        authCode,
        knownCode: knownSharecode,
        throttleMs: config.throttleMs,
        maxMatches: config.maxMatchesPerSync,
      });
    }

    if (shareCodes.length === 0) {
      await callbackFn(
        {
          jobId,
          matchId: `SYNC-NONE-${jobId}`,
          mapName: "unknown",
          playedAtUtc: new Date().toISOString(),
          scoreTeamA: 0,
          scoreTeamB: 0,
          replayStatus: REPLAY_STATUS_FAILED,
          errorMessage: "Brak nowych kodow meczow po ostatnim sharecode.",
          players: [],
        },
        config,
      );
      return { processed: 0, status: "NO_NEW_MATCHES" };
    }

    let queuedCount = 0;
    for (let i = 0; i < shareCodes.length; i += 1) {
      const code = shareCodes[i];
      const currentJobId = i === 0 ? jobId : null;

      await waitThrottle();
      const details = await gcClient.resolveMatchReplay(code);

      if (details.status === "EXPIRED_REPLAY" || !details.demoUrl) {
        await callbackFn(
          {
            jobId: currentJobId,
            matchId: `CS2-${details.matchId}`,
            mapName: "unknown",
            playedAtUtc: details.playedAtUtc,
            scoreTeamA: details.scoreTeamA,
            scoreTeamB: details.scoreTeamB,
            replayStatus: REPLAY_STATUS_EXPIRED,
            errorMessage: "Powtorka meczu wygasla na serwerach CDN Valve.",
            players: [],
          },
          config,
        );
        continue;
      }

      try {
        const tempFilePath = await downloadFn({
          demoUrl: details.demoUrl,
          destDir: config.demoTempDir,
          jobId: currentJobId || jobId,
          matchId: details.matchId,
        });

        await pushDemoParse({
          jobId: currentJobId || jobId,
          userId,
          steamId64,
          tempFilePath,
          sourceType: SOURCE_TYPE_STEAM_GC,
          requestedAtUtc: new Date().toISOString(),
          matchId: `CS2-${details.matchId}`,
          playedAtUtc: details.playedAtUtc,
        });
        queuedCount += 1;
      } catch (err) {
        if (err instanceof ExpiredReplayError) {
          await callbackFn(
            {
              jobId: currentJobId,
              matchId: `CS2-${details.matchId}`,
              mapName: "unknown",
              playedAtUtc: details.playedAtUtc,
              scoreTeamA: details.scoreTeamA,
              scoreTeamB: details.scoreTeamB,
              replayStatus: REPLAY_STATUS_EXPIRED,
              errorMessage: err.message,
              players: [],
            },
            config,
          );
          continue;
        }
        throw err;
      }
    }

    return { processed: queuedCount, status: "OK" };
  } catch (err) {
    await callbackFn(
      {
        jobId,
        matchId: `FAILED-${jobId}`,
        mapName: "unknown",
        playedAtUtc: new Date().toISOString(),
        scoreTeamA: 0,
        scoreTeamB: 0,
        replayStatus: REPLAY_STATUS_FAILED,
        errorMessage: String(err?.message || err).slice(0, 1000),
        players: [],
      },
      config,
    ).catch(() => {});

    return { processed: 0, status: "FAILED", error: String(err?.message || err) };
  }
}

export class GcQueueWorker {
  constructor(config, gcClient) {
    this._config = config;
    this._gcClient = gcClient;
    this._running = false;
    this._blockingRedis = null;
    this._publishRedis = null;
    this._waitThrottle = createThrottleGate(config.throttleMs);
    this.processedCount = 0;
    this.lastError = null;
  }

  get isRunning() {
    return this._running;
  }

  async start() {
    if (this._running) {
      return;
    }

    const redisOpts = {
      host: this._config.redisHost,
      port: this._config.redisPort,
      password: this._config.redisPassword,
      lazyConnect: true,
      maxRetriesPerRequest: null,
    };

    this._blockingRedis = new Redis(redisOpts);
    this._publishRedis = new Redis(redisOpts);

    // nie wywalamy procesu przy chwilowym restarcie Redisa
    this._blockingRedis.on("error", (err) => {
      this.lastError = err.message;
    });
    this._publishRedis.on("error", (err) => {
      this.lastError = err.message;
    });

    this._running = true;
    this._loopPromise = this._pollLoop();
  }

  async _pollLoop() {
    while (this._running) {
      try {
        const item = await this._blockingRedis.blpop(this._config.gcResolveQueue, 2);
        if (!item) {
          continue;
        }

        const [, rawPayload] = item;
        await processGcResolveJob(rawPayload, {
          config: this._config,
          gcClient: this._gcClient,
          waitThrottle: this._waitThrottle,
          pushDemoParse: async (msg) => {
            await this._publishRedis.rpush(this._config.demoParseQueue, JSON.stringify(msg));
          },
        });
        this.processedCount += 1;
        this.lastError = null;
      } catch (err) {
        if (!this._running) {
          break;
        }
        this.lastError = err.message;
        await new Promise((resolve) => setTimeout(resolve, 2000));
      }
    }
  }

  async stop() {
    this._running = false;
    this._gcClient.shutdown();
    if (this._blockingRedis) {
      this._blockingRedis.disconnect();
      this._blockingRedis = null;
    }
    if (this._publishRedis) {
      this._publishRedis.disconnect();
      this._publishRedis = null;
    }
  }
}
