import { ensureSchema, sql } from './db.js';
import { env } from './env.js';
import { ownerId } from './discord.js';
import { bearer, hashToken } from './security.js';
import { validDevice } from './validate.js';
import { json } from './http.js';

export interface AuthUser {
  id: string;
  name: string;
}

export type AuthResult = { ok: true; user: AuthUser } | { ok: false; response: Response };

/**
 * Token hash + device must match an active device, and the user must be in the allowlist (one statement, which also
 * gives the stored name) or be the app owner (cached; asked only when the list says no).
 */
export async function authenticate(req: Request): Promise<AuthResult> {
  const signedOut = { ok: false as const, response: json({ ok: false, reason: 'signed-out' }, 401) };
  const token = bearer(req.headers.get('authorization'));
  const device = req.headers.get('x-device');
  if (!token || !validDevice(device)) return signedOut;
  await ensureSchema();
  const hash = hashToken(token, env('TOKEN_PEPPER'));
  const rows = (await sql()`
    UPDATE devices d SET last_used = now()
    WHERE d.token_hash = ${hash} AND d.device_id = ${device} AND d.revoked_at IS NULL AND d.last_used > now() - interval '30 days'
    RETURNING d.discord_id,
      EXISTS (SELECT 1 FROM allowed a WHERE a.discord_id = d.discord_id) AS allowed,
      (SELECT u.name FROM users u WHERE u.discord_id = d.discord_id) AS name`) as { discord_id: string; allowed: boolean; name: string | null }[];
  if (rows.length === 0) return signedOut;
  const { discord_id: id, allowed, name } = rows[0];
  if (allowed !== true && id !== (await ownerId())) return { ok: false, response: json({ ok: false, reason: 'no-role' }, 403) };
  return { ok: true, user: { id, name: name ?? 'bilinmeyen' } };
}
