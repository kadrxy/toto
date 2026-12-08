import { ensureSchema, sql } from '../../lib/db.js';
import { json } from '../../lib/http.js';

export async function GET(req: Request): Promise<Response> {
  const id = new URL(req.url).searchParams.get('id') ?? '';
  if (!/^[0-9a-f]{32}$/.test(id)) return json({ status: 'expired' });
  await ensureSchema();
  const q = sql();
  const rows = (await q`SELECT status, discord_id, name, reason, (expires_at <= now()) AS expired FROM logins WHERE id = ${id}`) as {
    status: string; discord_id: string | null; name: string | null; reason: string | null; expired: boolean;
  }[];
  if (rows.length === 0) return json({ status: 'expired' });
  const r = rows[0];
  if (r.status === 'ok') {
    // Return the token exactly once: clear it atomically. RETURNING shows the row after SET,
    // so the old token comes from a locked subquery.
    const taken = (await q`UPDATE logins l SET token = NULL
      FROM (SELECT id, token FROM logins WHERE id = ${id} AND token IS NOT NULL AND expires_at > now() FOR UPDATE) old
      WHERE l.id = old.id RETURNING old.token AS token`) as { token: string }[];
    if (taken.length === 0) return json({ status: 'expired' });
    return json({ status: 'ok', token: taken[0].token, user: { id: r.discord_id, name: r.name } });
  }
  if (r.status === 'denied') return json({ status: 'denied', reason: r.reason ?? 'error' });
  if (r.expired) return json({ status: 'expired' });
  return json({ status: 'pending' });
}
