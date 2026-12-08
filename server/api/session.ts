import { waitUntil } from '@vercel/functions';
import { authenticate } from '../lib/auth.js';
import { ensureSchema } from '../lib/db.js';
import { json } from '../lib/http.js';
import { latestRelease } from '../lib/github.js';
import { noteProfile } from '../lib/profile.js';
import { communityFor } from '../lib/store.js';

export async function GET(req: Request): Promise<Response> {
  const auth = await authenticate(req);
  if (!auth.ok) return auth.response;
  await ensureSchema();
  // X-Profile (the game's local profile id) and the stats preview: after the answer, never waited for.
  waitUntil(noteProfile(auth.user.id, req.headers.get('x-profile')));
  const [release, codes] = await Promise.all([latestRelease(), communityFor(auth.user.id)]);
  return json({
    ok: true,
    user: auth.user,
    latest: release ? { version: release.version, notes: release.notes } : null,
    // The same per-caller version /api/codes answers, so the app refetches only when its view changed.
    codesVersion: codes.version,
  });
}
