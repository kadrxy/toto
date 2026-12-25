import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { fakeSql } from './fake-sql.js';
import { chain, fakeHits } from './fake-hits.js';

vi.mock('../lib/auth.js', () => ({ authenticate: vi.fn() }));
vi.mock('../lib/db.js', () => ({ ensureSchema: vi.fn(async () => {}), sql: vi.fn() }));
vi.mock('../lib/discord.js', () => ({ post: vi.fn(async () => {}) }));
vi.mock('../lib/github.js', () => ({ latestRelease: vi.fn() }));

import { POST } from '../api/download.js';
import { authenticate } from '../lib/auth.js';
import { sql } from '../lib/db.js';
import { post } from '../lib/discord.js';
import { latestRelease } from '../lib/github.js';
import { msgDownload } from '../lib/messages.js';

const A = '123456789012345678';
const B = '223456789012345678';
const rel = { version: '2.2.0', notes: '', assetId: 7, size: 10, sha256: 'a'.repeat(64), sigAssetId: 8 };
const req = () => new Request('https://srv.test/api/download', { method: 'POST' });
const as = (id: string) => vi.mocked(authenticate).mockResolvedValue({ ok: true, user: { id, name: 'n', allowed: false } });

let hits: ReturnType<typeof fakeHits>;
let fake: ReturnType<typeof fakeSql>;
const tickets = () => fake.calls.filter((c) => c.text.startsWith('INSERT INTO downloads'));

beforeEach(() => {
  vi.useFakeTimers({ toFake: ['Date'] });
  vi.setSystemTime(Date.UTC(2026, 11, 23, 10, 15, 0));
  vi.stubEnv('PUBLIC_BASE_URL', 'https://srv.test');
  hits = fakeHits();
  fake = fakeSql(chain(hits.handler));
  vi.mocked(sql).mockReturnValue(fake.q);
  as(A);
  vi.mocked(latestRelease).mockReset();
  vi.mocked(latestRelease).mockResolvedValue(rel);
  vi.mocked(post).mockClear();
});
afterEach(() => {
  vi.useRealTimers();
  vi.unstubAllEnvs();
});

describe('POST /api/download', () => {
  it('unauthenticated gets the auth 401 and counts nothing', async () => {
    const response = new Response('{"ok":false,"reason":"signed-out"}', { status: 401 });
    vi.mocked(authenticate).mockResolvedValue({ ok: false, response });
    expect((await POST(req())).status).toBe(401);
    expect(fake.calls).toEqual([]);
    expect(latestRelease).not.toHaveBeenCalled();
  });

  it('under the limit: as before, a ticket, the #log post and the release read, five times an hour', async () => {
    for (let n = 1; n <= 5; n++) {
      const res = await POST(req());
      expect(res.status).toBe(200);
      const { url } = (await res.json()) as { url: string };
      expect(url).toMatch(/^https:\/\/srv\.test\/api\/dl\/[0-9a-f]{32}$/);
      expect(tickets()).toHaveLength(n);
      expect(tickets()[n - 1].values.slice(1)).toEqual([A, '2.2.0']);
      expect(post).toHaveBeenCalledTimes(n);
      expect(post).toHaveBeenLastCalledWith('DISCORD_LOG_CHANNEL_ID', msgDownload(A, '2.2.0'));
      expect(latestRelease).toHaveBeenCalledTimes(n);
    }
  });

  it('over it: 429 with Retry-After, before the release read; no ticket, no #log post', async () => {
    for (let n = 0; n < 5; n++) await POST(req());
    vi.mocked(latestRelease).mockClear();
    vi.mocked(post).mockClear();
    const before = tickets().length;
    const res = await POST(req());
    expect(res.status).toBe(429);
    expect(await res.json()).toEqual({ ok: false, reason: 'limit' });
    expect(res.headers.get('retry-after')).toBe('2700');
    expect(latestRelease).not.toHaveBeenCalled();
    expect(post).not.toHaveBeenCalled();
    expect(tickets()).toHaveLength(before);
  });

  it('the window resets on the hour', async () => {
    for (let n = 0; n < 6; n++) await POST(req());
    expect((await POST(req())).status).toBe(429);
    vi.setSystemTime(Date.UTC(2026, 11, 23, 11, 0, 0));
    expect((await POST(req())).status).toBe(200);
    expect(post).toHaveBeenLastCalledWith('DISCORD_LOG_CHANNEL_ID', msgDownload(A, '2.2.0'));
  });

  it('another user is not affected', async () => {
    for (let n = 0; n < 6; n++) await POST(req());
    expect((await POST(req())).status).toBe(429);
    as(B);
    vi.mocked(post).mockClear();
    expect((await POST(req())).status).toBe(200);
    expect(post).toHaveBeenCalledWith('DISCORD_LOG_CHANNEL_ID', msgDownload(B, '2.2.0'));
  });

  it('no release is still the 404 and posts nothing', async () => {
    vi.mocked(latestRelease).mockResolvedValue(null);
    const res = await POST(req());
    expect(res.status).toBe(404);
    expect(await res.json()).toEqual({ error: 'no-release' });
    expect(post).not.toHaveBeenCalled();
    expect(tickets()).toEqual([]);
  });

  it('message text', () => {
    expect(msgDownload(A, '2.2.0')).toBe(`<@${A}> 2.2.0 sürümünü indirdi`);
  });
});
