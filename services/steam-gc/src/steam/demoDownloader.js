import { mkdir, unlink, writeFile } from "node:fs/promises";
import path from "node:path";

export class ExpiredReplayError extends Error {
  constructor(message) {
    super(message);
    this.name = "ExpiredReplayError";
  }
}

export function buildSafeDemoPath(destDir, jobId, matchId, demoUrl) {
  const safeJob = String(jobId).replace(/[^a-zA-Z0-9_-]/g, "");
  const safeMatch = String(matchId).replace(/[^a-zA-Z0-9_-]/g, "");
  const lowerUrl = (demoUrl || "").toLowerCase();
  const ext = lowerUrl.endsWith(".dem") ? ".dem" : ".dem.bz2";
  const fileName = `gc_${safeJob}_${safeMatch}${ext}`;
  return path.join(destDir, fileName);
}

export async function downloadDemoArchive({
  demoUrl,
  destDir,
  jobId,
  matchId,
  fetchImpl = fetch,
}) {
  if (!demoUrl || (!demoUrl.startsWith("http://") && !demoUrl.startsWith("https://"))) {
    throw new ExpiredReplayError("Brak poprawnego linku CDN do pobrania powtorki.");
  }

  const response = await fetchImpl(demoUrl, { method: "GET" });
  if (response.status === 404 || response.status === 410) {
    throw new ExpiredReplayError(`Powtorka meczu ${matchId} wygasla na serwerach CDN Valve (${response.status}).`);
  }

  if (!response.ok) {
    throw new Error(`Blad pobierania dema z CDN Valve (HTTP ${response.status}).`);
  }

  const arrayBuffer = await response.arrayBuffer();
  const bytes = Buffer.from(arrayBuffer);
  if (bytes.length === 0) {
    throw new Error("Pobrane archiwum demo ma rozmiar 0 bajtow.");
  }

  await mkdir(destDir, { recursive: true });
  const targetPath = buildSafeDemoPath(destDir, jobId, matchId, demoUrl);

  try {
    await writeFile(targetPath, bytes);
    return targetPath;
  } catch (err) {
    await unlink(targetPath).catch(() => {});
    throw err;
  }
}
