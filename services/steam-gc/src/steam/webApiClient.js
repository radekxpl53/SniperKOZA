const STEAM_NEXT_SHARECODE_URL =
  "https://api.steampowered.com/ICSGOPlayers_730/GetNextMatchSharingCode/v1";

export class SteamWebApiError extends Error {
  constructor(message, statusCode) {
    super(message);
    this.name = "SteamWebApiError";
    this.statusCode = statusCode;
  }
}

export async function fetchNextShareCode({
  apiKey,
  steamId64,
  authCode,
  knownCode,
  fetchImpl = fetch,
}) {
  if (!apiKey) {
    throw new SteamWebApiError("Brak klucza STEAM_WEB_API_KEY.", 500);
  }
  if (!knownCode) {
    return null;
  }

  const url = new URL(STEAM_NEXT_SHARECODE_URL);
  url.searchParams.set("key", apiKey);
  url.searchParams.set("steamid", steamId64);
  url.searchParams.set("steamidkey", authCode);
  url.searchParams.set("knowncode", knownCode);

  const response = await fetchImpl(url.toString(), { method: "GET" });

  // Valve zwraca 202 gdy gracz nie rozegral jeszcze nowszego meczu po knowncode
  if (response.status === 202) {
    return null;
  }

  if (!response.ok) {
    throw new SteamWebApiError(
      `Steam Web API zwrocilo status ${response.status} dla konta ${steamId64}.`,
      response.status,
    );
  }

  const payload = await response.json();
  const nextCode = payload?.result?.nextcode;
  if (!nextCode || nextCode === "n/a") {
    return null;
  }

  return nextCode.trim();
}

export async function collectNewShareCodes({
  apiKey,
  steamId64,
  authCode,
  knownCode,
  throttleMs = 1500,
  maxMatches = 5,
  fetchImpl = fetch,
  sleepFn = (ms) => new Promise((resolve) => setTimeout(resolve, ms)),
}) {
  if (!knownCode) {
    return [];
  }

  const discovered = [];
  let cursor = knownCode.trim();

  for (let i = 0; i < maxMatches; i += 1) {
    if (i > 0) {
      await sleepFn(throttleMs);
    }

    const nextCode = await fetchNextShareCode({
      apiKey,
      steamId64,
      authCode,
      knownCode: cursor,
      fetchImpl,
    });

    if (!nextCode || nextCode === cursor) {
      break;
    }

    discovered.push(nextCode);
    cursor = nextCode;
  }

  return discovered;
}
