import { ensureSchema, sql } from './db.js';
import { env } from './env.js';
import { bearer, hashToken } from './security.js';
import { validDevice, validVersion } from './validate.js';
import { json } from './http.js';

export interface AuthUser {
  id: string;
  name: string;
  /** In the `allowed` table: the contributor permission (the owner has it without a row, see `mayContribute`). */
  allowed: boolean;
}

export type AuthResult = { ok: true; user: AuthUser } | { ok: false; response: Response };

/**
 * Token hash + device must match an active device; any Discord account that signed in is accepted. One statement marks the
 * device used, stores a valid `X-Version` (an absent or invalid one keeps the stored version) and gives the stored name
 * and whether the user is in the `allowed` table.
 */
export async function authenticate(req: Request): Promise<AuthResult> {
  const signedOut = { ok: false as const, response: json({ ok: false, reason: 'signed-out' }, 401) };
  const token = bearer(req.headers.get('authorization'));
  const device = req.headers.get('x-device');
  if (!token || !validDevice(device)) return signedOut;
  await ensureSchema();
  const hash = hashToken(token, env('TOKEN_PEPPER'));
  const version = validVersion(req.headers.get('x-version'));
  const rows = (await sql()`
    UPDATE devices d SET last_used = now(), app_version = COALESCE(${version}, d.app_version)
    WHERE d.token_hash = ${hash} AND d.device_id = ${device} AND d.revoked_at IS NULL AND d.last_used > now() - interval '30 days'
    RETURNING d.discord_id,
      EXISTS (SELECT 1 FROM allowed a WHERE a.discord_id = d.discord_id) AS allowed,
      (SELECT u.name FROM users u WHERE u.discord_id = d.discord_id) AS name`) as { discord_id: string; allowed: boolean | null; name: string | null }[];
  if (rows.length === 0) return signedOut;
  const { discord_id: id, allowed, name } = rows[0];
  return { ok: true, user: { id, name: name ?? 'bilinmeyen', allowed: allowed === true } };
}
