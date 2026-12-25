import { authenticate } from '../lib/auth.js';
import { ensureSchema, sql } from '../lib/db.js';
import { baseUrl } from '../lib/env.js';
import { post } from '../lib/discord.js';
import { latestRelease } from '../lib/github.js';
import { json } from '../lib/http.js';
import { msgDownload } from '../lib/messages.js';
import { randomHex128 } from '../lib/security.js';
import { DOWNLOAD, throttle } from '../lib/throttle.js';

export async function POST(req: Request): Promise<Response> {
  const auth = await authenticate(req);
  if (!auth.ok) return auth.response;
  await ensureSchema();
  // Before the release read, the ticket and the #log post: over the limit nothing else happens.
  const limited = await throttle(auth.user.id, DOWNLOAD);
  if (limited) return limited;
  const release = await latestRelease();
  if (!release) return json({ error: 'no-release' }, 404);
  const ticket = randomHex128();
  await sql()`INSERT INTO downloads (ticket, discord_id, version) VALUES (${ticket}, ${auth.user.id}, ${release.version})`;
  await post('DISCORD_LOG_CHANNEL_ID', msgDownload(auth.user.id, release.version));
  return json({ url: `${baseUrl()}/api/dl/${ticket}` });
}
