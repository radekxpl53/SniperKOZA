import assert from "node:assert/strict";
import fs from "node:fs/promises";
import os from "node:os";
import path from "node:path";
import test from "node:test";

import { loadConfig } from "../src/config.js";
import { decryptAuthCode, encryptAuthCodeForTest } from "../src/crypto/aesProtector.js";
import { createHealthServer } from "../src/index.js";
import { downloadDemoArchive, ExpiredReplayError } from "../src/steam/demoDownloader.js";
import { extractMatchReplayDetails } from "../src/steam/gcClient.js";
import { decodeShareCode, encodeShareCode } from "../src/steam/sharecode.js";
import { collectNewShareCodes } from "../src/steam/webApiClient.js";
import { createThrottleGate, processGcResolveJob } from "../src/worker/gcQueueWorker.js";

test("aesProtector deszyfruje sekret w formacie v1 z AesSecretProtector.cs", () => {
  const secret = "testowy-klucz-aes";
  const encrypted = encryptAuthCodeForTest("CS2-AUTH-9988", secret);

  assert.ok(encrypted.startsWith("v1:"));
  assert.equal(decryptAuthCode(encrypted, secret), "CS2-AUTH-9988");
  assert.throws(() => decryptAuthCode("bad-format", secret));
});

test("decodeShareCode poprawnie odkodowuje matchId, outcomeId i token", () => {
  const code = encodeShareCode("3681234567890123456", "3681234567890129999", 4321);
  const decoded = decodeShareCode(code);

  assert.equal(decoded.matchId, "3681234567890123456");
  assert.equal(decoded.outcomeId, "3681234567890129999");
  assert.equal(decoded.token, 4321);
  assert.throws(() => decodeShareCode("INVALID-CODE"));
});

test("collectNewShareCodes odpytuje Steam Web API z zachowaniem throttlingu 1.5s", async () => {
  const delays = [];
  const next = await collectNewShareCodes({
    apiKey: "key",
    steamId64: "76561198000000001",
    authCode: "AUTH-CODE",
    knownCode: "CSGO-11111-11111-11111-11111-11111",
    throttleMs: 1500,
    maxMatches: 3,
    fetchImpl: async (url) => {
      if (url.includes("11111")) {
        return { status: 200, ok: true, json: async () => ({ result: { nextcode: "CSGO-22222-22222-22222-22222-22222" } }) };
      }
      return { status: 202, ok: true, json: async () => ({}) };
    },
    sleepFn: async (ms) => {
      delays.push(ms);
    },
  });

  assert.deepEqual(next, ["CSGO-22222-22222-22222-22222-22222"]);
  assert.deepEqual(delays, [1500]);
});

test("throttleGate wymusza odstep co najmniej 1500 ms miedzy wywolaniami", async () => {
  let fakeNow = 1000;
  const sleeps = [];
  const waitTurn = createThrottleGate(1500, async (ms) => {
    sleeps.push(ms);
    fakeNow += ms;
  });

  await waitTurn(() => fakeNow);
  fakeNow += 400;
  await waitTurn(() => fakeNow);

  assert.deepEqual(sleeps, [1100]);
});

test("downloadDemoArchive rozroznia wygasly link 410 i zapisuje plik .dem.bz2", async () => {
  const tmpDir = await fs.mkdtemp(path.join(os.tmpdir(), "steamgc-test-"));
  try {
    await assert.rejects(
      downloadDemoArchive({
        demoUrl: "http://replay.valve.net/730/expired.dem.bz2",
        destDir: tmpDir,
        jobId: "job-1",
        matchId: "123",
        fetchImpl: async () => ({ status: 410, ok: false }),
      }),
      ExpiredReplayError,
    );

    const savedPath = await downloadDemoArchive({
      demoUrl: "http://replay.valve.net/730/ok.dem.bz2",
      destDir: tmpDir,
      jobId: "job-1",
      matchId: "123",
      fetchImpl: async () => ({
        status: 200,
        ok: true,
        arrayBuffer: async () => Uint8Array.from([66, 90, 104]).buffer,
      }),
    });

    const content = await fs.readFile(savedPath);
    assert.equal(content.length, 3);
  } finally {
    await fs.rm(tmpDir, { recursive: true, force: true });
  }
});

test("processGcResolveJob pobiera demo i wrzuca zadanie na queue:demo_parse", async () => {
  const cfg = loadConfig({ STEAM_WEB_API_KEY: "api-key", DEMO_TEMP_DIR: "/tmp/demos" });
  const encrypted = encryptAuthCodeForTest("PLAIN-AUTH-CODE", cfg.aesKeyRaw);
  const pushed = [];
  const callbacks = [];

  const result = await processGcResolveJob(
    JSON.stringify({
      jobId: "11111111-1111-1111-1111-111111111111",
      userId: "22222222-2222-2222-2222-222222222222",
      steamId64: "76561198000000001",
      authCodeEnc: encrypted,
      knownSharecode: "CSGO-11111-11111-11111-11111-11111",
      requestedAtUtc: "2026-12-10T17:00:00Z",
    }),
    {
      config: cfg,
      collectCodesFn: async ({ authCode }) => {
        assert.equal(authCode, "PLAIN-AUTH-CODE");
        return ["CSGO-22222-22222-22222-22222-22222"];
      },
      gcClient: {
        resolveMatchReplay: async () => ({
          status: "AVAILABLE",
          matchId: "999888777",
          playedAtUtc: "2026-12-10T16:30:00.000Z",
          scoreTeamA: 13,
          scoreTeamB: 10,
          demoUrl: "http://replay.valve.net/730/999888777.dem.bz2",
        }),
      },
      downloadFn: async ({ matchId }) => `/tmp/demos/gc_${matchId}.dem.bz2`,
      pushDemoParse: async (msg) => pushed.push(msg),
      callbackFn: async (cb) => callbacks.push(cb),
    },
  );

  assert.equal(result.processed, 1);
  assert.equal(pushed.length, 1);
  assert.equal(pushed[0].sourceType, 1);
  assert.equal(pushed[0].tempFilePath, "/tmp/demos/gc_999888777.dem.bz2");
  assert.equal(pushed[0].matchId, "CS2-999888777");
  assert.equal(pushed[0].playedAtUtc, "2026-12-10T16:30:00.000Z");
  assert.equal(callbacks.length, 0);
});

test("processGcResolveJob zglasza ExpiredReplay (status 3) gdy demo wygaslo na CDN", async () => {
  const cfg = loadConfig({ STEAM_WEB_API_KEY: "api-key" });
  const encrypted = encryptAuthCodeForTest("PLAIN-AUTH-CODE", cfg.aesKeyRaw);
  const pushed = [];
  const callbacks = [];

  const details = extractMatchReplayDetails(
    { matchid: "555444333", matchtime: 1765300000, roundstatsall: [{ map: "", team_scores: [9, 13] }] },
    "555444333",
  );
  assert.equal(details.status, "EXPIRED_REPLAY");

  await processGcResolveJob(
    {
      jobId: "11111111-1111-1111-1111-111111111111",
      userId: "22222222-2222-2222-2222-222222222222",
      steamId64: "76561198000000001",
      authCodeEnc: encrypted,
      knownSharecode: "CSGO-11111-11111-11111-11111-11111",
    },
    {
      config: cfg,
      collectCodesFn: async () => ["CSGO-22222-22222-22222-22222-22222"],
      gcClient: { resolveMatchReplay: async () => details },
      pushDemoParse: async (msg) => pushed.push(msg),
      callbackFn: async (cb) => callbacks.push(cb),
    },
  );

  assert.equal(pushed.length, 0);
  assert.equal(callbacks.length, 1);
  assert.equal(callbacks[0].replayStatus, 3);
  assert.equal(callbacks[0].matchId, "CS2-555444333");
});

test("serwer HTTP /health zwraca status ok", async () => {
  const cfg = loadConfig({});
  const server = createHealthServer(cfg, { isConfigured: false, isConnected: false }, { isRunning: false, processedCount: 0 });
  await new Promise((resolve) => server.listen(0, "127.0.0.1", resolve));

  try {
    const { port } = server.address();
    const res = await fetch(`http://127.0.0.1:${port}/health`);
    const body = await res.json();
    assert.equal(res.status, 200);
    assert.equal(body.status, "ok");
    assert.equal(body.throttleMs, 1500);
  } finally {
    await new Promise((resolve) => server.close(resolve));
  }
});
