import { waitUntil } from '@vercel/functions';
import { authenticate } from '../lib/auth.js';
import { ensureSchema } from '../lib/db.js';
import { json, readJson } from '../lib/http.js';
import { latestRelease } from '../lib/github.js';
import { mayContribute } from '../lib/permission.js';
import { noteProfile, parseProfileLink, profileOf, refreshProfile, setProfileLink, unlockProfile } from '../lib/profile.js';
import { communityFor } from '../lib/store.js';

export async function GET(req: Request): Promise<Response> {
  const auth = await authenticate(req);
  if (!auth.ok) return auth.response;
  await ensureSchema();
  const { id, name } = auth.user;
  // X-Profile (the game's local profile id) and the stats preview: after the answer, never waited for.
  waitUntil(noteProfile(id, req.headers.get('x-profile')));
  const [release, codes, contributor, profile] = await Promise.all([latestRelease(), communityFor(id), mayContribute(auth.user), profileOf(id)]);
  return json({
    ok: true,
    user: { id, name },
    // May write to the community data (a new code, a confirm, a vote, a withdraw).
    contributor,
    // The stored stats page, as the settings field shows it.
    profile,
    latest: release ? { version: release.version, notes: release.notes } : null,
    // The same per-caller version /api/codes answers, so the app refetches only when its view changed.
    codesVersion: codes.version,
  });
}

/**
 * body {profile}: a stats-page link is stored, normalised and locked (the X-Profile header no longer replaces it); its
 * preview is read after the answer when the page is due (at most one read per user per 10 minutes, see setProfileLink).
 * Exactly "" clears the page and its card and unlocks. Anything else is 400 invalid and changes nothing. Other body keys
 * are ignored.
 */
export async function POST(req: Request): Promise<Response> {
  const auth = await authenticate(req);
  if (!auth.ok) return auth.response;
  const body = await readJson(req);
  const value = typeof body === 'object' && body !== null && !Array.isArray(body) ? (body as { profile?: unknown }).profile : undefined;
  if (value === '') {
    await unlockProfile(auth.user.id);
    return json({ ok: true, profile: null });
  }
  const url = parseProfileLink(value);
  if (url === null) return json({ ok: false, reason: 'invalid' }, 400);
  if (await setProfileLink(auth.user.id, url, auth.user.name)) waitUntil(refreshProfile(auth.user.id));
  return json({ ok: true, profile: url });
}
