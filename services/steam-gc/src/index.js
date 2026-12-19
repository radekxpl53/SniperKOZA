import http from "node:http";

import { loadConfig } from "./config.js";
import { SteamGcClient } from "./steam/gcClient.js";
import { GcQueueWorker } from "./worker/gcQueueWorker.js";

export function createHealthServer(config, gcClient, worker) {
  return http.createServer((req, res) => {
    if (req.method === "GET" && (req.url === "/health" || req.url === "/api/steam-gc/health")) {
      res.writeHead(200, { "Content-Type": "application/json" });
      res.end(
        JSON.stringify({
          status: "ok",
          service: config.serviceName,
          gcConfigured: gcClient.isConfigured,
          gcConnected: gcClient.isConnected,
          workerRunning: worker.isRunning,
          processedCount: worker.processedCount,
          queue: config.gcResolveQueue,
          throttleMs: config.throttleMs,
          timestampUtc: new Date().toISOString(),
        }),
      );
      return;
    }

    res.writeHead(404, { "Content-Type": "application/json" });
    res.end(JSON.stringify({ error: "Not Found" }));
  });
}

async function main() {
  const config = loadConfig();
  const gcClient = new SteamGcClient(config);
  const worker = new GcQueueWorker(config, gcClient);
  const server = createHealthServer(config, gcClient, worker);

  if (process.env.STEAM_GC_DISABLE_WORKER !== "true") {
    await worker.start();
  }

  server.listen(config.port, "0.0.0.0", () => {
    console.log(`[steam-gc] dziala na porcie ${config.port} (kolejka=${config.gcResolveQueue}, throttle=${config.throttleMs}ms)`);
  });

  const shutdown = async () => {
    await worker.stop();
    server.close();
  };

  process.on("SIGINT", shutdown);
  process.on("SIGTERM", shutdown);
}

const isEntrypoint = process.argv[1] && import.meta.url.endsWith(process.argv[1].replace(/\\/g, "/"));
if (isEntrypoint) {
  main().catch((err) => {
    console.error("[steam-gc] krytyczny blad startu:", err);
    process.exit(1);
  });
}
