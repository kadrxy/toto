import { ensureSchema, sql } from '../../lib/db.js';
import { baseUrl, env } from '../../lib/env.js';
import { html } from '../../lib/http.js';
import { page } from '../../lib/pages.js';

export async function GET(req: Request): Promise<Response> {
  const id = new URL(req.url).searchParams.get('id') ?? '';
  if (!/^[0-9a-f]{32}$/.test(id)) return html(page('Sign-in failed. Try again from the app.', false), 400);
  await ensureSchema();
  const rows = (await sql()`SELECT id FROM logins WHERE id = ${id} AND status = 'pending' AND expires_at > now()`) as unknown[];
  if (rows.length === 0) return html(page('Sign-in failed. Try again from the app.', false), 400);
  const url = new URL('https://discord.com/oauth2/authorize');
  url.searchParams.set('client_id', env('DISCORD_CLIENT_ID'));
  url.searchParams.set('response_type', 'code');
  url.searchParams.set('scope', 'identify');
  url.searchParams.set('redirect_uri', `${baseUrl()}/api/login/callback`);
  url.searchParams.set('state', id);
  return new Response(null, { status: 302, headers: { location: url.toString(), 'cache-control': 'no-store' } });
}
