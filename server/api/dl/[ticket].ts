import { ensureSchema, sql } from '../../lib/db.js';
import { html } from '../../lib/http.js';
import { assetLink, latestRelease } from '../../lib/github.js';
import { page } from '../../lib/pages.js';

const GONE = 'This download link was already used or has expired.';

export async function GET(req: Request): Promise<Response> {
  const url = new URL(req.url);
  const ticket = url.searchParams.get('ticket') ?? url.pathname.split('/').pop() ?? '';
  if (!/^[0-9a-f]{32}$/.test(ticket)) return html(page(GONE, false), 410);
  await ensureSchema();
  // Single use, 5 minutes: claim atomically.
  const rows = (await sql()`UPDATE downloads SET used_at = now()
    WHERE ticket = ${ticket} AND used_at IS NULL AND created_at > now() - interval '5 minutes' RETURNING ticket`) as unknown[];
  if (rows.length === 0) return html(page(GONE, false), 410);
  const release = await latestRelease();
  const link = release ? await assetLink(release.assetId) : null;
  if (!link) {
    await sql()`UPDATE downloads SET used_at = NULL WHERE ticket = ${ticket}`;
    return html(page('The download is not ready right now. Try again from the app.', false), 502);
  }
  return new Response(null, { status: 302, headers: { location: link, 'cache-control': 'no-store' } });
}
