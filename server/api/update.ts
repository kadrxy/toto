import { authenticate } from '../lib/auth.js';
import { post } from '../lib/discord.js';
import { assetRange, assetSignature, latestRelease } from '../lib/github.js';
import { json } from '../lib/http.js';
import { msgAutoDownload } from '../lib/messages.js';

const CHUNK_SIZE = 4 * 1024 * 1024;

export async function GET(req: Request): Promise<Response> {
  const auth = await authenticate(req);
  if (!auth.ok) return auth.response;
  const release = await latestRelease();
  if (!release || !release.sha256 || !(release.size > 0) || release.sigAssetId === null) return json({ ok: false, reason: 'none' }, 404);
  const chunks = Math.ceil(release.size / CHUNK_SIZE);

  const params = new URL(req.url).searchParams;
  const v = params.get('v');
  const i = params.get('i');
  if (v === null && i === null) {
    const sig = await assetSignature(release.sigAssetId);
    if (!sig) return json({ ok: false, reason: 'none' }, 404);
    return json({ version: release.version, size: release.size, sha256: release.sha256, sig, chunkSize: CHUNK_SIZE, chunks });
  }
  if (v === null || i === null) return json({ ok: false, reason: 'bad-request' }, 400);
  if (v !== release.version) return json({ ok: false, reason: 'stale' }, 409);
  if (!/^[0-9]{1,3}$/.test(i) || Number(i) >= chunks) return json({ ok: false, reason: 'bad-request' }, 400);

  const k = Number(i);
  const start = k * CHUNK_SIZE;
  const end = Math.min(release.size, (k + 1) * CHUNK_SIZE) - 1;
  const bytes = await assetRange(release.assetId, start, end);
  if (!bytes) return json({ ok: false, reason: 'error' }, 502);
  if (k === chunks - 1) await post('DISCORD_LOG_CHANNEL_ID', msgAutoDownload(auth.user.id, release.version));
  return new Response(bytes, { status: 200, headers: { 'content-type': 'application/octet-stream', 'cache-control': 'no-store' } });
}
