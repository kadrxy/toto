import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { fakeSql, type Call } from './fake-sql.js';

vi.mock('../lib/db.js', () => ({ ensureSchema: vi.fn(async () => {}), sql: vi.fn() }));
vi.mock('../lib/discord.js', () => ({ exchangeCode: vi.fn(), ownerId: vi.fn(), post: vi.fn(async () => {}) }));

import { GET } from '../api/login/[step].js';
import { sql } from '../lib/db.js';
import { exchangeCode, ownerId, post } from '../lib/discord.js';
import { msgLogin, msgRevoked } from '../lib/messages.js';

const OWNER = '999999999999999999';
const USER = '123456789012345678';
const STATE = 'ab'.repeat(16);

let calls: Call[];
let evicted: { device_id: string }[];

const req = (path = '/api/login/callback?') => new Request(`https://srv.test${path}state=${STATE}&code=oauth-code`);
const find = (start: string) => calls.filter((c) => c.text.startsWith(start));

beforeEach(() => {
  vi.stubEnv('PUBLIC_BASE_URL', 'https://srv.test');
  vi.stubEnv('TOKEN_PEPPER', 'test-pepper');
  evicted = [];
  const fake = fakeSql((text) => {
    if (text.startsWith("UPDATE logins SET status = 'processing'")) return [{ device_id: 'device-1234' }];
    if (text.startsWith('SELECT count(*)::int AS n FROM devices')) return [{ n: 1 }];
    if (text.startsWith('UPDATE devices SET revoked_at = now() WHERE discord_id = $ AND revoked_at IS NULL AND id NOT IN')) return evicted;
    return [];
  });
  calls = fake.calls;
  vi.mocked(sql).mockReturnValue(fake.q);
  vi.mocked(exchangeCode).mockReset();
  vi.mocked(exchangeCode).mockResolvedValue({ id: USER, username: 'ali_user', globalName: 'Ali' });
  vi.mocked(ownerId).mockReset();
  vi.mocked(ownerId).mockResolvedValue(OWNER);
  vi.mocked(post).mockClear();
});
afterEach(() => vi.unstubAllEnvs());

/** A completed sign-in: the users row, the device, the login marked ok and the page. */
async function expectSignedIn(res: Response, id: string) {
  expect(res.status).toBe(200);
  expect(await res.text()).toContain('Signed in. You can go back to the app.');
  expect(find('INSERT INTO users')[0].values[0]).toBe(id);
  expect(find('INSERT INTO devices')).toHaveLength(1);
  expect(find("UPDATE logins SET status = 'ok'")).toHaveLength(1);
  expect(find("UPDATE logins SET status = 'denied'")).toHaveLength(0);
}

describe('login callback', () => {
  it('signs in with the OAuth name; #log gets the login post only', async () => {
    await expectSignedIn(await GET(req()), USER);
    expect(find('INSERT INTO users')[0].values).toEqual([USER, 'Ali', 'Ali']);
    expect(post).toHaveBeenCalledTimes(1);
    expect(post).toHaveBeenCalledWith('DISCORD_LOG_CHANNEL_ID', msgLogin(USER, 1));
  });

  it('the name falls back to the username', async () => {
    vi.mocked(exchangeCode).mockResolvedValue({ id: USER, username: 'ali_user' });
    await GET(req());
    expect(find('INSERT INTO users')[0].values).toEqual([USER, 'ali_user', 'ali_user']);
  });

  it('a user without an allowed row signs in like anyone else; #log gets only the login post', async () => {
    vi.mocked(exchangeCode).mockResolvedValue({ id: USER, username: 'ali_user', globalName: '**@everyone** Ali' });
    await expectSignedIn(await GET(req()), USER);
    // Nobody is asked: neither the allowed table nor the owner.
    expect(calls.some((c) => c.text.includes('allowed'))).toBe(false);
    expect(ownerId).not.toHaveBeenCalled();
    expect(post).toHaveBeenCalledTimes(1);
    expect(post).toHaveBeenCalledWith('DISCORD_LOG_CHANNEL_ID', msgLogin(USER, 1));
    expect(vi.mocked(post).mock.calls[0]).toHaveLength(2);
  });

  it('an evicted device still gets its #log post before the login post', async () => {
    evicted = [{ device_id: 'old-device-1' }];
    await expectSignedIn(await GET(req()), USER);
    expect(vi.mocked(post).mock.calls).toEqual([
      ['DISCORD_LOG_CHANNEL_ID', msgRevoked(USER)],
      ['DISCORD_LOG_CHANNEL_ID', msgLogin(USER, 1)],
    ]);
  });

  it('the owner signs in without being in the list', async () => {
    vi.mocked(exchangeCode).mockResolvedValue({ id: OWNER, username: 'owner' });
    await expectSignedIn(await GET(req()), OWNER);
  });

  it('an owner lookup failure changes nothing: the user signs in', async () => {
    vi.mocked(ownerId).mockResolvedValue(null);
    await expectSignedIn(await GET(req()), USER);
    vi.mocked(ownerId).mockRejectedValue(new Error('discord down'));
    calls.length = 0;
    vi.mocked(exchangeCode).mockResolvedValue({ id: OWNER, username: 'owner' });
    await expectSignedIn(await GET(req()), OWNER);
  });

  it('the redirect URI stays <base>/api/login/callback', async () => {
    await GET(req());
    expect(vi.mocked(exchangeCode).mock.calls[0]).toEqual(['oauth-code', 'https://srv.test/api/login/callback']);
    // Reached through the dynamic route's own form, the URI Discord checks is the same.
    calls.length = 0;
    await expectSignedIn(await GET(req('/api/login/[step]?step=callback&')), USER);
    expect(vi.mocked(exchangeCode).mock.calls[1]).toEqual(['oauth-code', 'https://srv.test/api/login/callback']);
  });

  it('a cancelled or failed Discord answer is still denied', async () => {
    const cancelled = await GET(new Request(`https://srv.test/api/login/callback?state=${STATE}&error=access_denied`));
    expect(cancelled.status).toBe(400);
    expect(find("UPDATE logins SET status = 'denied'")[0].values).toEqual(['cancelled', STATE]);
    calls.length = 0;
    vi.mocked(exchangeCode).mockResolvedValue(null);
    expect((await GET(req())).status).toBe(400);
    expect(find("UPDATE logins SET status = 'denied'")[0].values).toEqual(['error', STATE]);
    expect(find('INSERT INTO devices')).toHaveLength(0);
    expect(post).not.toHaveBeenCalled();
  });

  it('poll answers a stored denial as cancelled or the generic error, never a pre-deploy no-role', async () => {
    const answer = async (stored: string | null) => {
      const fake = fakeSql((text) =>
        text.startsWith('SELECT status, discord_id, name, reason')
          ? [{ status: 'denied', discord_id: null, name: null, reason: stored, expired: false }]
          : [],
      );
      vi.mocked(sql).mockReturnValue(fake.q);
      return (await (await GET(new Request(`https://srv.test/api/login/poll?id=${STATE}`))).json()) as unknown;
    };
    expect(await answer('cancelled')).toEqual({ status: 'denied', reason: 'cancelled' });
    expect(await answer('error')).toEqual({ status: 'denied', reason: 'error' });
    expect(await answer(null)).toEqual({ status: 'denied', reason: 'error' });
    expect(await answer('no-role')).toEqual({ status: 'denied', reason: 'error' });
    expect(await answer('anything else')).toEqual({ status: 'denied', reason: 'error' });
  });
});
