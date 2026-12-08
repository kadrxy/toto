import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { fakeSql } from './fake-sql.js';

vi.mock('../lib/db.js', () => ({ ensureSchema: vi.fn(async () => {}), sql: vi.fn() }));
vi.mock('../lib/discord.js', () => ({ ownerId: vi.fn() }));

import { authenticate } from '../lib/auth.js';
import { sql } from '../lib/db.js';
import { ownerId } from '../lib/discord.js';
import { hashToken } from '../lib/security.js';

const OWNER = '999999999999999999';
const USER = '123456789012345678';
const TOKEN = 'a'.repeat(43);
const DEVICE = 'device-1234';

const req = (auth = `Bearer ${TOKEN}`, device = DEVICE) =>
  new Request('https://x.test/api/session', { headers: { authorization: auth, 'x-device': device } });

function rows(r: unknown[]) {
  const fake = fakeSql(() => r);
  vi.mocked(sql).mockReturnValue(fake.q);
  return fake;
}

beforeEach(() => {
  vi.stubEnv('TOKEN_PEPPER', 'test-pepper');
  vi.mocked(ownerId).mockReset();
  vi.mocked(ownerId).mockResolvedValue(OWNER);
});
afterEach(() => vi.unstubAllEnvs());

describe('authenticate', () => {
  it('allowed: one statement matches the device, tells allowed and gives the stored name; no owner lookup', async () => {
    const fake = rows([{ discord_id: USER, allowed: true, name: 'Ali' }]);
    const r = await authenticate(req());
    expect(r).toEqual({ ok: true, user: { id: USER, name: 'Ali' } });
    expect(fake.calls).toHaveLength(1);
    const { text, values } = fake.calls[0];
    expect(text).toContain('UPDATE devices d SET last_used = now()');
    expect(text).toContain('d.revoked_at IS NULL');
    expect(text).toContain("d.last_used > now() - interval '30 days'");
    expect(text).toContain('EXISTS (SELECT 1 FROM allowed a WHERE a.discord_id = d.discord_id) AS allowed');
    expect(text).toContain('(SELECT u.name FROM users u WHERE u.discord_id = d.discord_id) AS name');
    expect(values).toEqual([hashToken(TOKEN, 'test-pepper'), DEVICE]);
    expect(ownerId).not.toHaveBeenCalled();
  });

  it('not allowed and not the owner: 403 no-role', async () => {
    rows([{ discord_id: USER, allowed: false, name: 'Ali' }]);
    const r = await authenticate(req());
    expect(r.ok).toBe(false);
    if (r.ok) return;
    expect(r.response.status).toBe(403);
    expect(await r.response.json()).toEqual({ ok: false, reason: 'no-role' });
    expect(ownerId).toHaveBeenCalledTimes(1);
  });

  it('the owner is allowed without a row', async () => {
    rows([{ discord_id: OWNER, allowed: false, name: 'Owner' }]);
    expect(await authenticate(req())).toEqual({ ok: true, user: { id: OWNER, name: 'Owner' } });
  });

  it('a failed owner lookup means not the owner', async () => {
    vi.mocked(ownerId).mockResolvedValue(null);
    rows([{ discord_id: OWNER, allowed: false, name: 'Owner' }]);
    const r = await authenticate(req());
    expect(r.ok).toBe(false);
    if (!r.ok) expect(r.response.status).toBe(403);
  });

  it('a missing users row gives the default name', async () => {
    rows([{ discord_id: USER, allowed: true, name: null }]);
    expect(await authenticate(req())).toEqual({ ok: true, user: { id: USER, name: 'bilinmeyen' } });
  });

  it('no matching device: 401 signed-out', async () => {
    rows([]);
    const r = await authenticate(req());
    expect(r.ok).toBe(false);
    if (r.ok) return;
    expect(r.response.status).toBe(401);
    expect(await r.response.json()).toEqual({ ok: false, reason: 'signed-out' });
  });

  it('bad headers never reach the database', async () => {
    const fake = rows([]);
    for (const r of [req('Basic abc'), req(`Bearer ${TOKEN}`, 'bad device!')]) {
      const out = await authenticate(r);
      expect(out.ok).toBe(false);
      if (!out.ok) expect(out.response.status).toBe(401);
    }
    expect(fake.calls).toHaveLength(0);
  });
});
