import GlobalOffensive from "globaloffensive";
import SteamTotp from "steam-totp";
import SteamUser from "steam-user";

import { decodeShareCode } from "./sharecode.js";

const CS2_APP_ID = 730;
const DEFAULT_GC_TIMEOUT_MS = 15000;

export function extractMatchReplayDetails(matchInfo, fallbackMatchId) {
  if (!matchInfo) {
    return {
      status: "EXPIRED_REPLAY",
      matchId: String(fallbackMatchId),
      playedAtUtc: null,
      scoreTeamA: 0,
      scoreTeamB: 0,
      demoUrl: null,
    };
  }

  const rounds = Array.isArray(matchInfo.roundstatsall) ? matchInfo.roundstatsall : [];
  const lastRound = rounds.length > 0 ? rounds[rounds.length - 1] : matchInfo.roundstats_legacy;
  const rawMapUrl = typeof lastRound?.map === "string" ? lastRound.map.trim() : "";
  const hasHttpUrl = rawMapUrl.startsWith("http://") || rawMapUrl.startsWith("https://");

  const scores = Array.isArray(lastRound?.team_scores) ? lastRound.team_scores : [0, 0];
  const matchTimeSec = Number(matchInfo.matchtime || 0);
  const playedAtUtc = matchTimeSec > 0 ? new Date(matchTimeSec * 1000).toISOString() : null;
  const resolvedMatchId = String(matchInfo.matchid || fallbackMatchId);

  return {
    status: hasHttpUrl ? "AVAILABLE" : "EXPIRED_REPLAY",
    matchId: resolvedMatchId,
    playedAtUtc,
    scoreTeamA: Number(scores[0] || 0),
    scoreTeamB: Number(scores[1] || 0),
    demoUrl: hasHttpUrl ? rawMapUrl : null,
  };
}

export class SteamGcClient {
  constructor(config) {
    this._config = config;
    this._steam = null;
    this._csgo = null;
    this._gcConnected = false;
    this._connectPromise = null;
  }

  get isConfigured() {
    return Boolean(this._config.steamUsername && this._config.steamPassword);
  }

  get isConnected() {
    return this._gcConnected;
  }

  async ensureConnected() {
    if (this._gcConnected) {
      return;
    }

    if (!this.isConfigured) {
      throw new Error("Brak danych logowania konta bota Steam GC (STEAM_GC_USERNAME / STEAM_GC_PASSWORD).");
    }

    if (this._connectPromise) {
      return this._connectPromise;
    }

    this._connectPromise = this._connectInternal().finally(() => {
      this._connectPromise = null;
    });

    return this._connectPromise;
  }

  async _connectInternal() {
    const steam = new SteamUser({ autoRelogin: true });
    const csgo = new GlobalOffensive(steam);

    this._steam = steam;
    this._csgo = csgo;

    await new Promise((resolve, reject) => {
      const timeout = setTimeout(() => {
        reject(new Error("Przekroczono czas oczekiwania na polaczenie z CS2 Game Coordinatorem."));
      }, DEFAULT_GC_TIMEOUT_MS);

      const fail = (err) => {
        clearTimeout(timeout);
        this._gcConnected = false;
        reject(err);
      };

      steam.once("error", fail);

      csgo.once("connectedToGC", () => {
        clearTimeout(timeout);
        steam.removeListener("error", fail);
        this._gcConnected = true;
        resolve();
      });

      csgo.on("disconnectedFromGC", () => {
        this._gcConnected = false;
      });

      steam.once("loggedOn", () => {
        steam.setPersona(SteamUser.EPersonaState.Online);
        steam.gamesPlayed([CS2_APP_ID]);
      });

      const logOnOptions = {
        accountName: this._config.steamUsername,
        password: this._config.steamPassword,
      };

      if (this._config.steamSharedSecret) {
        logOnOptions.twoFactorCode = SteamTotp.generateAuthCode(this._config.steamSharedSecret);
      }

      steam.logOn(logOnOptions);
    });
  }

  async resolveMatchReplay(shareCode) {
    await this.ensureConnected();

    const decoded = decodeShareCode(shareCode);
    const requestPayload = {
      matchId: decoded.matchId,
      outcomeId: decoded.outcomeId,
      token: decoded.token,
    };

    return new Promise((resolve, reject) => {
      const timer = setTimeout(() => {
        this._csgo.removeListener("matchList", onMatchList);
        reject(new Error(`Brak odpowiedzi z Game Coordinatora dla meczu ${decoded.matchId}.`));
      }, DEFAULT_GC_TIMEOUT_MS);

      const onMatchList = (matches) => {
        const list = Array.isArray(matches) ? matches : [];
        const matched = list.find((m) => String(m?.matchid || "") === decoded.matchId) || list[0];
        clearTimeout(timer);
        this._csgo.removeListener("matchList", onMatchList);
        resolve(extractMatchReplayDetails(matched, decoded.matchId));
      };

      this._csgo.on("matchList", onMatchList);
      this._csgo.requestGame(requestPayload);
    });
  }

  shutdown() {
    this._gcConnected = false;
    if (this._steam) {
      this._steam.logOff();
      this._steam = null;
      this._csgo = null;
    }
  }
}
