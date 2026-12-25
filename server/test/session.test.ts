import { beforeEach, describe, expect, it, vi } from 'vitest';
import { fakeSql, type Call } from './fake-sql.js';

vi.mock('../lib/db.js', () => ({ ensureSchema: vi.fn(async () => {}), sql: vi.fn() }));
vi.mock('../lib/auth.js', () => ({ authenticate: vi.fn() }));
vi.mock('../lib/discord.js', () => ({ ownerId: vi.fn() }));
vi.mock('../lib/github.js', () => ({ latestRelease: vi.fn(async () => ({ version: '2.2.0', notes: 'n' })) }));
vi.mock('../lib/store.js', () => ({ communityFor: vi.fn(async () => ({ version: 'abcdefabcdef', entries: [], contributors: [] })) }));
vi.mock('@vercel/functions', () => ({ waitUntil: vi.fn() }));
// The header and the preview work have their own tests (profile.test.ts); here they are only recorded.
vi.mock('../lib/profile.js', async (importOriginal) => ({
  ...(await importOriginal<typeof import('../lib/profile.js')>()),
  noteProfile: vi.fn(async () => {}),
  refreshProfile: vi.fn(async () => {}),
}));

import { waitUntil } from '@vercel/functions';
import { GET, POST } from '../api/session.js';
import { authenticate, type AuthUser } from '../lib/auth.js';
import { sql } from '../lib/db.js';
import { ownerId } from '../lib/discord.js';
import { refreshProfile } from '../lib/profile.js';

const ME = '123456789012345678';
const OWNER = '999999999999999999';
const SLUG = 'https://outlasttrialsstats.com/@Kadrxy';

// The G5 profile-link vectors (shared with the app's tests).
const VALID: [string, string][] = [
  ['https://outlasttrialsstats.com/@Kadrxy', 'https://outlasttrialsstats.com/@Kadrxy'],
  ['  https://outlasttrialsstats.com/@a.b_c-d/  ', 'https://outlasttrialsstats.com/@a.b_c-d'],
  ['https://outlasttrialsstats.com/profile/0F8FAD5B-D9CB-469F-A165-70867728950E', 'https://outlasttrialsstats.com/profile/0f8fad5b-d9cb-469f-a165-70867728950e'],
  [`https://outlasttrialsstats.com/@${'a'.repeat(64)}`, `https://outlasttrialsstats.com/@${'a'.repeat(64)}`],
];
const INVALID = [
  '',
  '   ',
  'http://outlasttrialsstats.com/@a',
  'https://www.outlasttrialsstats.com/@a',
  'https://OUTLASTTRIALSSTATS.com/@a',
  'https://outlasttrialsstats.com/@',
  `https://outlasttrialsstats.com/@${'a'.repeat(65)}`,
  'https://outlasttrialsstats.com/@a?x=1',
  'https://outlasttrialsstats.com/@a#x',
  'https://outlasttrialsstats.com/@a/b',
  'https://outlasttrialsstats.com//@a',
  'https://outlasttrialsstats.com/@ğ',
  'https://outlasttrialsstats.com/@a\nb',
  'https://outlasttrialsstats.com/profile/0f8fad5b-d9cb-469f-a165-70867728950',
  'https://outlasttrialsstats.com/profile/{0f8fad5b-d9cb-469f-a165-70867728950e}',
];

interface Row {
  profile_url: string | null;
  profile_locked: boolean;
}
let users: Map<string, Row>;
let calls: Call[];
let failReads: boolean;

const as = (user: Partial<AuthUser> = {}) =>
  vi.mocked(authenticate).mockResolvedValue({ ok: true, user: { id: ME, name: 'Ben', allowed: false, ...user } });
const get = async () => (await (await GET(new Request('https://x.test/api/session'))).json()) as Record<string, unknown>;
const postRaw = async (body: string) => {
  const res = await POST(new Request('https://x.test/api/session', { method: 'POST', body }));
  return { status: res.status, body: (await res.json()) as unknown };
};
const postJson = (body: unknown) => postRaw(JSON.stringify(body));
const writes = () => calls.filter((c) => /^(UPDATE|INSERT|DELETE)\b/.test(c.text));

beforeEach(() => {
  vi.clearAllMocks();
  users = new Map([[ME, { profile_url: null, profile_locked: false }]]);
  failReads = false;
  const fake = fakeSql((text, v) => {
    const id = v[0] as string;
    if (text.startsWith('SELECT profile_url FROM users WHERE discord_id = $')) {
      if (failReads) throw new Error('db down');
      const u = users.get(id);
      return u ? [{ profile_url: u.profile_url }] : [];
    }
    // The player's link (the fetch cooldown is modelled in profile.test.ts): the same locked page changes nothing.
    if (text.startsWith('INSERT INTO users (discord_id, name, profile_url, profile_locked)')) {
      const [, , url] = v as string[];
      const u = users.get(id);
      if (u && u.profile_url === url && u.profile_locked) return [];
      users.set(id, { profile_url: url, profile_locked: true });
      return [{ due: true }];
    }
    if (text.startsWith('UPDATE users SET profile_url = NULL')) {
      users.set(id, { profile_url: null, profile_locked: false });
      return [];
    }
    throw new Error(`unexpected SQL: ${text}`);
  });
  calls = fake.calls;
  vi.mocked(sql).mockReturnValue(fake.q);
  vi.mocked(ownerId).mockResolvedValue(OWNER);
  as();
});

describe('GET /api/session', () => {
  it('GET answers user {id, name} only, contributor, profile, latest and codesVersion', async () => {
    users.set(ME, { profile_url: SLUG, profile_locked: true });
    const body = await get();
    expect(Object.keys(body)).toEqual(['ok', 'user', 'contributor', 'profile', 'latest', 'codesVersion']);
    expect(Object.keys(body.user as object)).toEqual(['id', 'name']);
    expect(body).toEqual({
      ok: true,
      user: { id: ME, name: 'Ben' },
      contributor: false,
      profile: SLUG,
      latest: { version: '2.2.0', notes: 'n' },
      codesVersion: 'abcdefabcdef',
    });
    // The header work still goes after the answer.
    expect(waitUntil).toHaveBeenCalledTimes(1);
  });

  it('contributor: true for an allowed row, true for the owner, false otherwise', async () => {
    as({ allowed: true });
    expect((await get()).contributor).toBe(true);
    expect(ownerId).not.toHaveBeenCalled();
    as({ id: OWNER, allowed: false });
    expect((await get()).contributor).toBe(true);
    as({ allowed: false });
    expect((await get()).contributor).toBe(false);
    // A failed owner lookup is not the owner.
    vi.mocked(ownerId).mockResolvedValue(null);
    as({ id: OWNER, allowed: false });
    expect((await get()).contributor).toBe(false);
  });

  it('profile: the stored link; null without one; null when the read fails', async () => {
    users.set(ME, { profile_url: 'https://outlasttrialsstats.com/profile/0f8fad5b-d9cb-469f-a165-70867728950e', profile_locked: false });
    expect((await get()).profile).toBe('https://outlasttrialsstats.com/profile/0f8fad5b-d9cb-469f-a165-70867728950e');
    users.set(ME, { profile_url: null, profile_locked: false });
    expect((await get()).profile).toBeNull();
    users.delete(ME);
    expect((await get()).profile).toBeNull();
    users.set(ME, { profile_url: SLUG, profile_locked: true });
    failReads = true;
    const body = await get();
    expect(body.ok).toBe(true);
    expect(body.profile).toBeNull();
  });

  it('GET signed out passes the 401 through', async () => {
    vi.mocked(authenticate).mockResolvedValue({ ok: false, response: new Response('{"ok":false,"reason":"signed-out"}', { status: 401 }) });
    expect((await GET(new Request('https://x.test/api/session'))).status).toBe(401);
    expect(calls).toHaveLength(0);
  });
});

describe('POST /api/session', () => {
  it('POST {profile: link} stores the normalised link locked and refreshes the card after the answer', async () => {
    expect(await postJson({ profile: `${SLUG}/` })).toEqual({ status: 200, body: { ok: true, profile: SLUG } });
    const lock = calls.filter((c) => c.text.startsWith('INSERT INTO users (discord_id, name, profile_url, profile_locked)'));
    expect(lock).toHaveLength(1);
    expect(lock[0].text).toContain('RETURNING game_checked_at IS NULL AS due');
    // A change inside the cooldown is marked, so the read comes when the cooldown ends.
    expect(lock[0].text).toContain('game_pending = users.game_pending OR users.profile_url IS DISTINCT FROM EXCLUDED.profile_url');
    expect(lock[0].values).toEqual([ME, 'Ben', SLUG, '10 minutes']);
    expect(users.get(ME)).toEqual({ profile_url: SLUG, profile_locked: true });
    expect(refreshProfile).toHaveBeenCalledWith(ME);
    expect(waitUntil).toHaveBeenCalledTimes(1);
    expect(vi.mocked(waitUntil).mock.calls[0][0]).toBe(vi.mocked(refreshProfile).mock.results[0].value);
    // Extra keys are ignored; the same page again is not due, so nothing more is read.
    expect(await postJson({ profile: SLUG, other: 1, contributor: true })).toEqual({ status: 200, body: { ok: true, profile: SLUG } });
    expect(refreshProfile).toHaveBeenCalledTimes(1);
    expect(waitUntil).toHaveBeenCalledTimes(1);
  });

  it('POST {profile: ""} clears the link and the card and unlocks', async () => {
    users.set(ME, { profile_url: SLUG, profile_locked: true });
    expect(await postJson({ profile: '' })).toEqual({ status: 200, body: { ok: true, profile: null } });
    const unlock = writes();
    expect(unlock).toHaveLength(1);
    expect(unlock[0].values).toEqual([ME]);
    for (const part of ['profile_url = NULL', 'profile_locked = false', 'game_pending = false', 'game_name = NULL', 'game_icon = NULL', 'game_prestige = NULL', 'game_level = NULL']) {
      expect(unlock[0].text).toContain(part);
    }
    // The last read time stays, so a clear cannot skip the fetch cooldown.
    expect(unlock[0].text).not.toContain('game_checked_at');
    expect(users.get(ME)).toEqual({ profile_url: null, profile_locked: false });
    expect(refreshProfile).not.toHaveBeenCalled();
    expect((await get()).profile).toBeNull();
  });

  it('POST bad bodies are 400 invalid and change nothing', async () => {
    users.set(ME, { profile_url: SLUG, profile_locked: true });
    const bad: unknown[] = [null, [], {}, 5, 'x', { profile: null }, { profile: 5 }, { profile: [SLUG] }, { profile: { url: SLUG } }, { Profile: SLUG }];
    for (const link of INVALID.filter((x) => x !== '')) bad.push({ profile: link });
    for (const b of bad) expect(await postJson(b), JSON.stringify(b)).toEqual({ status: 400, body: { ok: false, reason: 'invalid' } });
    // Not JSON, empty, and a valid link padded past 8 KiB.
    for (const raw of ['not json', '', '{"profile":', JSON.stringify({ profile: SLUG, pad: 'x'.repeat(9 * 1024) })]) {
      expect(await postRaw(raw), raw.slice(0, 30)).toEqual({ status: 400, body: { ok: false, reason: 'invalid' } });
    }
    expect(writes()).toHaveLength(0);
    expect(users.get(ME)).toEqual({ profile_url: SLUG, profile_locked: true });
    expect(waitUntil).not.toHaveBeenCalled();
  });

  it('POST normalises every G5 valid vector', async () => {
    for (const [input, stored] of VALID) {
      expect(await postJson({ profile: input }), input).toEqual({ status: 200, body: { ok: true, profile: stored } });
      expect(users.get(ME)).toEqual({ profile_url: stored, profile_locked: true });
    }
  });

  it('POST signed out passes the 401 through', async () => {
    vi.mocked(authenticate).mockResolvedValue({ ok: false, response: new Response('{"ok":false,"reason":"signed-out"}', { status: 401 }) });
    const req = new Request('https://x.test/api/session', { method: 'POST', body: JSON.stringify({ profile: SLUG }) });
    const res = await POST(req);
    expect(res.status).toBe(401);
    expect(await res.json()).toEqual({ ok: false, reason: 'signed-out' });
    expect(req.bodyUsed).toBe(false);
    expect(calls).toHaveLength(0);
  });
});
