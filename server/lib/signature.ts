// Discord interaction signatures: Ed25519 over `timestamp + body` with the app's public key (Web Crypto).

/** Requests whose timestamp is further than this from now are refused (replay window). */
export const MAX_SKEW_SECONDS = 300;

const PUBLIC_KEY_HEX = /^[0-9a-fA-F]{64}$/;
const SIGNATURE_HEX = /^[0-9a-fA-F]{128}$/;
const TIMESTAMP = /^[0-9]{1,12}$/;

/** Bytes of an even-length hex string, or null for anything else. */
export function hexBytes(s: string): Uint8Array<ArrayBuffer> | null {
  if (!/^(?:[0-9a-fA-F]{2})*$/.test(s)) return null;
  const out = new Uint8Array(s.length / 2);
  for (let i = 0; i < out.length; i++) out[i] = parseInt(s.slice(i * 2, i * 2 + 2), 16);
  return out;
}

let cached: { hex: string; key: CryptoKey } | null = null;

/** The Ed25519 verify key from 64 hex characters, or null (missing, malformed or refused by Web Crypto). */
export async function publicKey(hex: string | undefined): Promise<CryptoKey | null> {
  if (typeof hex !== 'string' || !PUBLIC_KEY_HEX.test(hex)) return null;
  if (cached?.hex === hex) return cached.key;
  try {
    const key = await crypto.subtle.importKey('raw', hexBytes(hex)!, { name: 'Ed25519' }, false, ['verify']);
    cached = { hex, key };
    return key;
  } catch {
    return null;
  }
}

/** True only for a well-formed, fresh, valid signature of `timestamp + body`. Never throws. */
export async function verifyInteraction(
  publicKeyHex: string | undefined,
  signature: string | null,
  timestamp: string | null,
  body: string,
  nowMs: number,
): Promise<boolean> {
  if (signature === null || timestamp === null) return false;
  if (!TIMESTAMP.test(timestamp) || Math.abs(nowMs / 1000 - Number(timestamp)) > MAX_SKEW_SECONDS) return false;
  if (!SIGNATURE_HEX.test(signature)) return false;
  const key = await publicKey(publicKeyHex);
  if (!key) return false;
  try {
    return await crypto.subtle.verify('Ed25519', key, hexBytes(signature)!, new TextEncoder().encode(timestamp + body));
  } catch {
    return false;
  }
}
