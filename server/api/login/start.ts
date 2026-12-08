import { ensureSchema, sql } from '../../lib/db.js';
import { baseUrl } from '../../lib/env.js';
import { json, readJson } from '../../lib/http.js';
import { randomHex128 } from '../../lib/security.js';
import { validDevice } from '../../lib/validate.js';

export async function POST(req: Request): Promise<Response> {
  const body = (await readJson(req)) as { device?: unknown } | null;
  if (!body || !validDevice(body.device)) return json({ error: 'invalid' }, 400);
  await ensureSchema();
  const id = randomHex128();
  await sql()`UPDATE logins SET token = NULL WHERE token IS NOT NULL AND expires_at < now()`;
  await sql()`DELETE FROM logins WHERE expires_at < now() - interval '1 day'`;
  await sql()`INSERT INTO logins (id, device_id, expires_at) VALUES (${id}, ${body.device}, now() + interval '10 minutes')`;
  return json({ id, url: `${baseUrl()}/api/login/go?id=${id}` });
}
