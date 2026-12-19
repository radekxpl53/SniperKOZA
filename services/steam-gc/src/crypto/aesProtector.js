import crypto from "node:crypto";

const TAG_LENGTH = 16;

// zgodne z AesSecretProtector.cs w SniperKOZA.Modules.Identity
export function deriveAesKey(rawSecret) {
  if (!rawSecret || !rawSecret.trim()) {
    throw new Error("Klucz szyfrowania AES nie moze byc pusty.");
  }
  return crypto.createHash("sha256").update(rawSecret.trim(), "utf8").digest();
}

export function decryptAuthCode(protectedText, rawSecret) {
  if (!protectedText || !protectedText.trim()) {
    throw new Error("Zaszyfrowany AuthCode jest pusty.");
  }

  const trimmed = protectedText.trim();
  const parts = trimmed.split(":");
  if (parts.length !== 4 || parts[0] !== "v1") {
    throw new Error("Nieprawidlowy format zaszyfrowanego sekretu (oczekiwano v1:nonce:tag:cipher).");
  }

  const key = deriveAesKey(rawSecret);
  const nonce = Buffer.from(parts[1], "base64");
  const tag = Buffer.from(parts[2], "base64");
  const ciphertext = Buffer.from(parts[3], "base64");

  if (tag.length !== TAG_LENGTH) {
    throw new Error("Nieprawidlowa dlugosc tagu AES-GCM.");
  }

  const decipher = crypto.createDecipheriv("aes-256-gcm", key, nonce);
  decipher.setAuthTag(tag);
  const plaintext = Buffer.concat([decipher.update(ciphertext), decipher.final()]);
  return plaintext.toString("utf8");
}

export function encryptAuthCodeForTest(plaintext, rawSecret) {
  const key = deriveAesKey(rawSecret);
  const nonce = crypto.randomBytes(12);
  const cipher = crypto.createCipheriv("aes-256-gcm", key, nonce);
  const encrypted = Buffer.concat([cipher.update(plaintext, "utf8"), cipher.final()]);
  const tag = cipher.getAuthTag();
  return `v1:${nonce.toString("base64")}:${tag.toString("base64")}:${encrypted.toString("base64")}`;
}
