import { loadConfig } from "./config.js";

const config = loadConfig();
console.log(`[steam-gc] start szkieletu serwisu ${config.serviceName} (kolejka=${config.gcResolveQueue})`);
