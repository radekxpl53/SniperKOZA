const DEV_FALLBACK_AES_KEY = "sniperkoza-dev-aes-key-do-not-use-in-prod";

export function loadConfig(env = process.env) {
  const isProduction = (env.NODE_ENV || "").toLowerCase() === "production";
  const configuredAes = (env.ENCRYPTION_AES_KEY || "").trim();

  if (!configuredAes && isProduction) {
    throw new Error("ENCRYPTION_AES_KEY musi byc ustawione poza trybem rozwojowym.");
  }

  return {
    serviceName: "sniperkoza-steam-gc",
    port: Number.parseInt(env.STEAM_GC_PORT || "3001", 10),
    redisHost: env.REDIS_HOST || "localhost",
    redisPort: Number.parseInt(env.REDIS_PORT || "6379", 10),
    redisPassword: (env.REDIS_PASSWORD || "").trim() || undefined,
    gcResolveQueue: env.GC_RESOLVE_QUEUE || "queue:gc_resolve",
    demoParseQueue: env.DEMO_PARSE_QUEUE || "queue:demo_parse",
    backendCallbackUrl: env.BACKEND_CALLBACK_URL || "http://localhost:8080/api/matches/ingest/callback",
    demoTempDir: env.DEMO_TEMP_DIR || "/tmp/demos",
    steamWebApiKey: (env.STEAM_WEB_API_KEY || "").trim(),
    steamUsername: (env.STEAM_GC_USERNAME || "").trim(),
    steamPassword: (env.STEAM_GC_PASSWORD || "").trim(),
    steamSharedSecret: (env.STEAM_GC_SHARED_SECRET || "").trim(),
    steamIdentitySecret: (env.STEAM_GC_IDENTITY_SECRET || "").trim(),
    aesKeyRaw: configuredAes || DEV_FALLBACK_AES_KEY,
    throttleMs: Math.max(1500, Number.parseInt(env.STEAM_GC_THROTTLE_MS || "1500", 10)),
    maxMatchesPerSync: Math.max(1, Number.parseInt(env.STEAM_GC_MAX_MATCHES_PER_SYNC || "5", 10)),
  };
}
