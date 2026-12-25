// Discord sign-in, one function for its four steps (Vercel's function limit): api/login/[step].ts routes
// POST /api/login/start, GET /api/login/go, GET /api/login/poll and GET /api/login/callback (the Discord redirect URI) here.
import { ensureSchema, sql } from './db.js';
import { MAX_DEVICES } from './devices.js';
import { exchangeCode, post } from './discord.js';
import { baseUrl, env } from './env.js';
import { html, json, readJson } from './http.js';
import { msgLogin, msgRevoked } from './messages.js';
import { page } from './pages.js';
import { hashToken, newToken, pickName, randomHex128 } from './security.js';
import { validDevice } from './validate.js';

export type LoginStep = 'start' | 'go' | 'poll' | 'callback';

const STEPS: readonly string[] = ['start', 'go', 'poll', 'callback'] satisfies LoginStep[];
const isStep = (v: string | null | undefined): v is LoginStep => v != null && STEPS.includes(v);

/**
 * The step of a login URL: its last path segment when that is a step; when that segment is the dynamic route's own name
 * (`[step]` or `%5Bstep%5D`, the form Vercel hands over unrewritten), its `step` query; else null.
 */
export function loginStep(url: URL): LoginStep | null {
  const last = url.pathname.slice(url.pathname.lastIndexOf('/') + 1);
  if (isStep(last)) return last;
  if (last !== '[step]' && last.toLowerCase() !== '%5bstep%5d') return null;
  const query = url.searchParams.get('step');
  return isStep(query) ? query : null;
}

const FAIL = 'Sign-in failed. Try again from the app.';

/** body {device}: a pending login (10 minutes) and the URL the app opens in the browser. */
export async function startPOST(req: Request): Promise<Response> {
  const body = (await readJson(req)) as { device?: unknown } | null;
  if (!body || !validDevice(body.device)) return json({ error: 'invalid' }, 400);
  await ensureSchema();
  const id = randomHex128();
  await sql()`UPDATE logins SET token = NULL WHERE token IS NOT NULL AND expires_at < now()`;
  await sql()`DELETE FROM logins WHERE expires_at < now() - interval '1 day'`;
  await sql()`INSERT INTO logins (id, device_id, expires_at) VALUES (${id}, ${body.device}, now() + interval '10 minutes')`;
  return json({ id, url: `${baseUrl()}/api/login/go?id=${id}` });
}

/** ?id=: sends the browser to Discord's consent page for a pending login. */
export async function goGET(req: Request): Promise<Response> {
  const id = new URL(req.url).searchParams.get('id') ?? '';
  if (!/^[0-9a-f]{32}$/.test(id)) return html(page(FAIL, false), 400);
  await ensureSchema();
  const rows = (await sql()`SELECT id FROM logins WHERE id = ${id} AND status = 'pending' AND expires_at > now()`) as unknown[];
  if (rows.length === 0) return html(page(FAIL, false), 400);
  const url = new URL('https://discord.com/oauth2/authorize');
  url.searchParams.set('client_id', env('DISCORD_CLIENT_ID'));
  url.searchParams.set('response_type', 'code');
  url.searchParams.set('scope', 'identify');
  url.searchParams.set('redirect_uri', `${baseUrl()}/api/login/callback`);
  url.searchParams.set('state', id);
  return new Response(null, { status: 302, headers: { location: url.toString(), 'cache-control': 'no-store' } });
}

/** ?id=: the app's wait for the browser; the token is handed out exactly once. */
export async function pollGET(req: Request): Promise<Response> {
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
  // Only the two reasons the app knows; a stored one from before open sign-in (`no-role`) reads as the generic error.
  if (r.status === 'denied') return json({ status: 'denied', reason: r.reason === 'cancelled' ? 'cancelled' : 'error' });
  if (r.expired) return json({ status: 'expired' });
  return json({ status: 'pending' });
}

/** Discord's redirect (?state=&code=): any Discord account signs in; the device gets a token and #log the login post. */
export async function callbackGET(req: Request): Promise<Response> {
  const params = new URL(req.url).searchParams;
  const state = params.get('state') ?? '';
  const code = params.get('code');
  if (!/^[0-9a-f]{32}$/.test(state)) return html(page(FAIL, false), 400);
  await ensureSchema();
  const q = sql();

  // The state must match an unexpired pending login; claim it so a replay fails.
  const claimed = (await q`
    UPDATE logins SET status = 'processing'
    WHERE id = ${state} AND status = 'pending' AND expires_at > now()
    RETURNING device_id`) as { device_id: string }[];
  if (claimed.length === 0) return html(page(FAIL, false), 400);
  const deviceId = claimed[0].device_id;

  const deny = async (reason: string) => {
    await q`UPDATE logins SET status = 'denied', reason = ${reason} WHERE id = ${state}`;
  };

  if (!code) {
    await deny(params.get('error') === 'access_denied' ? 'cancelled' : 'error');
    return html(page(FAIL, false), 400);
  }

  try {
    const user = await exchangeCode(code, `${baseUrl()}/api/login/callback`);
    if (!user) {
      await deny('error');
      return html(page(FAIL, false), 400);
    }
    const name = pickName(null, user.globalName, user.username);

    await q`INSERT INTO users (discord_id, name) VALUES (${user.id}, ${name})
            ON CONFLICT (discord_id) DO UPDATE SET name = ${name}, last_seen = now()`;

    // The same device signing in again replaces its own row.
    await q`UPDATE devices SET revoked_at = now() WHERE discord_id = ${user.id} AND device_id = ${deviceId} AND revoked_at IS NULL`;

    const token = newToken();
    const hash = hashToken(token, env('TOKEN_PEPPER'));
    await q`INSERT INTO devices (discord_id, device_id, token_hash) VALUES (${user.id}, ${deviceId}, ${hash})`;
    // Cap in one statement after the insert: concurrent logins converge on the newest MAX_DEVICES.
    const evicted = (await q`UPDATE devices SET revoked_at = now()
      WHERE discord_id = ${user.id} AND revoked_at IS NULL AND id NOT IN (
        SELECT id FROM devices WHERE discord_id = ${user.id} AND revoked_at IS NULL
        ORDER BY last_used DESC, id DESC LIMIT ${MAX_DEVICES})
      RETURNING device_id`) as { device_id: string }[];
    await q`UPDATE logins SET status = 'ok', discord_id = ${user.id}, name = ${name}, token = ${token},
      expires_at = greatest(expires_at, now() + interval '2 minutes') WHERE id = ${state}`;

    const left = (await q`SELECT count(*)::int AS n FROM devices WHERE discord_id = ${user.id} AND revoked_at IS NULL`) as { n: number }[];
    const count = left[0]?.n ?? 1;
    if (evicted.length > 0) await post('DISCORD_LOG_CHANNEL_ID', msgRevoked(user.id));
    await post('DISCORD_LOG_CHANNEL_ID', msgLogin(user.id, count));
    return html(page('Signed in. You can go back to the app.', true));
  } catch {
    await deny('error').catch(() => {});
    return html(page(FAIL, false), 500);
  }
}
