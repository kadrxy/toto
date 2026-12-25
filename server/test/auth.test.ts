import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { fakeSql } from './fake-sql.js';

vi.mock('../lib/db.js', () => ({ ensureSchema: vi.fn(async () => {}), sql: vi.fn() }));
vi.mock('../lib/discord.js', () => ({ ownerId: vi.fn() }));

import { authenticate } from '../lib/auth.js';
import { sql } from '../lib/db.js';
import { ownerId } from '../lib/discord.js';
import { hashToken } from '../lib/security.js';
import { validVersion } from '../lib/validate.js';

const OWNER = '999999999999999999';
const USER = '123456789012345678';
const TOKEN = 'a'.repeat(43);
const DEVICE = 'device-1234';

const req = (auth = `Bearer ${TOKEN}`, device = DEVICE, version?: string) =>
  new Request('https://x.test/api/session', {
    headers: { authorization: auth, 'x-device': device, ...(version !== undefined ? { 'x-version': version } : {}) },
  });

function rows(r: unknown[]) {
  const fake = fakeSql(() => r);
  vi.mocked(sql).mockReturnValue(fake.q);
  return fake;
}

// The G5 version vectors (shared with the app's tests).
const VALID_VERSIONS = ['2.2.0', '0.0.0', '9999.9999.9999'];
const INVALID_VERSIONS = ['', 'v2.2.0', '2.2', '2.2.0.0', '10000.0.0', '2.2.0 ', '２.２.０', '2.2.-1', '1'.repeat(5000)];

beforeEach(() => {
  vi.stubEnv('TOKEN_PEPPER', 'test-pepper');
  vi.mocked(ownerId).mockReset();
  vi.mocked(ownerId).mockResolvedValue(OWNER);
});
afterEach(() => vi.unstubAllEnvs());

describe('authenticate', () => {
  it('one statement matches the device, tells allowed and gives the stored name; no owner lookup', async () => {
    const fake = rows([{ discord_id: USER, allowed: true, name: 'Ali' }]);
    const r = await authenticate(req());
    expect(r).toEqual({ ok: true, user: { id: USER, name: 'Ali', allowed: true } });
    expect(fake.calls).toHaveLength(1);
    const { text, values } = fake.calls[0];
    expect(text).toContain('UPDATE devices d SET last_used = now(), app_version = COALESCE($, d.app_version)');
    expect(text).toContain('d.revoked_at IS NULL');
    expect(text).toContain("d.last_used > now() - interval '30 days'");
    expect(text).toContain('EXISTS (SELECT 1 FROM allowed a WHERE a.discord_id = d.discord_id) AS allowed');
    expect(text).toContain('(SELECT u.name FROM users u WHERE u.discord_id = d.discord_id) AS name');
    // No X-Version: null, so the stored version stays.
    expect(values).toEqual([null, hashToken(TOKEN, 'test-pepper'), DEVICE]);
    expect(ownerId).not.toHaveBeenCalled();
  });

  it('any active device is accepted; allowed is told and the name given; no owner lookup', async () => {
    rows([{ discord_id: USER, allowed: false, name: 'Ali' }]);
    expect(await authenticate(req())).toEqual({ ok: true, user: { id: USER, name: 'Ali', allowed: false } });
    rows([{ discord_id: OWNER, allowed: false, name: 'Owner' }]);
    expect(await authenticate(req())).toEqual({ ok: true, user: { id: OWNER, name: 'Owner', allowed: false } });
    // Anything but a real true is not allowed.
    rows([{ discord_id: USER, allowed: null, name: 'Ali' }]);
    expect(await authenticate(req())).toEqual({ ok: true, user: { id: USER, name: 'Ali', allowed: false } });
    expect(ownerId).not.toHaveBeenCalled();
  });

  it('X-Version: a valid x.y.z is passed to the statement', async () => {
    for (const v of VALID_VERSIONS) {
      const fake = rows([{ discord_id: USER, allowed: true, name: 'Ali' }]);
      expect((await authenticate(req(undefined, undefined, v))).ok).toBe(true);
      expect(fake.calls).toHaveLength(1);
      expect(fake.calls[0].text).toContain('app_version = COALESCE($, d.app_version)');
      expect(fake.calls[0].values).toEqual([v, hashToken(TOKEN, 'test-pepper'), DEVICE]);
    }
  });

  it('X-Version: a bad value keeps the stored one and the request still passes', async () => {
    // A header holds bytes: the full-width digits arrive as Node reads their UTF-8 bytes (latin1), and HTTP trims the
    // spaces around a value, so '2.2.0 ' is left to the validVersion test.
    const asHeader = (v: string) => Buffer.from(v, 'utf8').toString('latin1');
    for (const v of INVALID_VERSIONS.filter((x) => x !== '2.2.0 ').map(asHeader)) {
      const fake = rows([{ discord_id: USER, allowed: false, name: 'Ali' }]);
      const r = await authenticate(req(undefined, undefined, v));
      expect(r.ok, JSON.stringify(v.slice(0, 20))).toBe(true);
      expect(fake.calls).toHaveLength(1);
      expect(fake.calls[0].values[0]).toBeNull();
    }
  });

  it('validVersion takes a plain x.y.z only', () => {
    for (const v of VALID_VERSIONS) expect(validVersion(v)).toBe(v);
    expect(validVersion(null)).toBeNull();
    for (const v of INVALID_VERSIONS) expect(validVersion(v), JSON.stringify(v.slice(0, 20))).toBeNull();
    // Line breaks never pass for an end of input.
    expect(validVersion('2.2.0\n')).toBeNull();
    expect(validVersion('\n2.2.0')).toBeNull();
  });

  it('a missing users row gives the default name', async () => {
    rows([{ discord_id: USER, allowed: true, name: null }]);
    expect(await authenticate(req())).toEqual({ ok: true, user: { id: USER, name: 'bilinmeyen', allowed: true } });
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
