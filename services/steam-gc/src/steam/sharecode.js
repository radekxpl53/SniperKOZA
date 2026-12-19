const DICTIONARY = "ABCDEFGHJKLMNOPQRSTUVWXYZabcdefhijkmnopqrstuvwxyz23456789";
const SHARECODE_PATTERN = /^CSGO(-[A-Za-z0-9]{5}){5}$/;

export function isValidShareCode(code) {
  return typeof code === "string" && SHARECODE_PATTERN.test(code.trim());
}

// dekoduje kod meczu CSGO-xxxxx-... na matchId, outcomeId oraz token pod Game Coordinatora
export function decodeShareCode(code) {
  if (!isValidShareCode(code)) {
    throw new Error(`Nieprawidlowy format sharecode: ${code}`);
  }

  const stripped = code.trim().slice(5).replace(/-/g, "");
  let total = 0n;
  const base = BigInt(DICTIONARY.length);

  for (let i = stripped.length - 1; i >= 0; i -= 1) {
    const idx = DICTIONARY.indexOf(stripped[i]);
    if (idx === -1) {
      throw new Error(`Niedozwolony znak w sharecode: ${stripped[i]}`);
    }
    total = total * base + BigInt(idx);
  }

  const hex = total.toString(16).padStart(36, "0");
  const bytes = Buffer.from(hex, "hex");
  if (bytes.length !== 18) {
    throw new Error("Dekodowany bufor sharecode nie ma 18 bajtow.");
  }

  const matchId = bytes.readBigUInt64LE(0).toString();
  const outcomeId = bytes.readBigUInt64LE(8).toString();
  const token = bytes.readUInt16LE(16);

  return {
    shareCode: code.trim(),
    matchId,
    outcomeId,
    token,
  };
}

export function encodeShareCode(matchId, outcomeId, token) {
  const bytes = Buffer.alloc(18);
  bytes.writeBigUInt64LE(BigInt(matchId), 0);
  bytes.writeBigUInt64LE(BigInt(outcomeId), 8);
  bytes.writeUInt16LE(Number(token), 16);

  let total = BigInt(`0x${bytes.toString("hex")}`);
  const base = BigInt(DICTIONARY.length);
  const chars = [];

  for (let i = 0; i < 25; i += 1) {
    const rem = Number(total % base);
    chars.push(DICTIONARY[rem]);
    total /= base;
  }

  const raw = chars.join("");
  const parts = [raw.slice(0, 5), raw.slice(5, 10), raw.slice(10, 15), raw.slice(15, 20), raw.slice(20, 25)];
  return `CSGO-${parts.join("-")}`;
}
