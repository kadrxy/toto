import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { fakeSql, type Call } from './fake-sql.js';

vi.mock('../lib/db.js', () => ({ ensureSchema: vi.fn(async () => {}), sql: vi.fn() }));
vi.mock('../lib/discord.js', () => ({ exchangeCode: vi.fn(), ownerId: vi.fn(), post: vi.fn(async () => {}) }));

import { GET } from '../api/login/callback.js';
import { sql } from '../lib/db.js';
import { exchangeCode, ownerId, post } from '../lib/discord.js';
import { msgDeniedNotAllowed, msgLogin } from '../lib/messages.js';

const OWNER = '999999999999999999';
const USER = '123456789012345678';
const STATE = 'ab'.repeat(16);

let allowed: Set<string>;
let calls: Call[];

const req = () => new Request(`https://srv.test/api/login/callback?state=${STATE}&code=oauth-code`);
const find = (start: string) => calls.filter((c) => c.text.startsWith(start));

beforeEach(() => {
  vi.stubEnv('PUBLIC_BASE_URL', 'https://srv.test');
  vi.stubEnv('TOKEN_PEPPER', 'test-pepper');
  allowed = new Set();
  const fake = fakeSql((text, values) => {
    if (text.startsWith("UPDATE logins SET status = 'processing'")) return [{ device_id: 'device-1234' }];
    if (text.startsWith('SELECT 1 AS hit FROM allowed')) return allowed.has(values[0] as string) ? [{ hit: 1 }] : [];
    if (text.startsWith('SELECT count(*)::int AS n FROM devices')) return [{ n: 1 }];
    return [];
  });
  calls = fake.calls;
  vi.mocked(sql).mockReturnValue(fake.q);
  vi.mocked(exchangeCode).mockResolvedValue({ id: USER, username: 'ali_user', globalName: 'Ali' });
  vi.mocked(ownerId).mockReset();
  vi.mocked(ownerId).mockResolvedValue(OWNER);
  vi.mocked(post).mockClear();
});
afterEach(() => vi.unstubAllEnvs());

describe('login callback', () => {
  it('allowed: signs in with the OAuth name, no button post', async () => {
    allowed.add(USER);
    const res = await GET(req());
    expect(res.status).toBe(200);
    expect(await res.text()).toContain('Signed in. You can go back to the app.');
    expect(find('INSERT INTO users')[0].values).toEqual([USER, 'Ali', 'Ali']);
    expect(find("UPDATE logins SET status = 'ok'")).toHaveLength(1);
    expect(find('INSERT INTO devices')).toHaveLength(1);
    expect(post).toHaveBeenCalledTimes(1);
    expect(post).toHaveBeenCalledWith('DISCORD_LOG_CHANNEL_ID', msgLogin(USER, 1));
    expect(ownerId).not.toHaveBeenCalled();
  });

  it('the name falls back to the username', async () => {
    allowed.add(USER);
    vi.mocked(exchangeCode).mockResolvedValue({ id: USER, username: 'ali_user' });
    await GET(req());
    expect(find('INSERT INTO users')[0].values).toEqual([USER, 'ali_user', 'ali_user']);
  });

  it('denied: wire reason no-role, the page text, a #log post with the İzin ver button', async () => {
    vi.mocked(exchangeCode).mockResolvedValue({ id: USER, username: 'ali_user', globalName: '**@everyone** Ali' });
    const res = await GET(req());
    expect(res.status).toBe(200);
    expect(await res.text()).toContain('This account is not allowed yet. Ask the owner.');
    const denied = find("UPDATE logins SET status = 'denied'");
    expect(denied).toHaveLength(1);
    expect(denied[0].values).toEqual(['no-role', STATE]);
    expect(post).toHaveBeenCalledTimes(1);
    expect(post).toHaveBeenCalledWith('DISCORD_LOG_CHANNEL_ID', msgDeniedNotAllowed(USER, 'everyone Ali'), {
      label: 'İzin ver',
      customId: `allow:${USER}`,
    });
    expect(msgDeniedNotAllowed(USER, 'everyone Ali')).toBe(`<@${USER}> (everyone Ali) giriş denedi: izin yok`);
    expect(find('INSERT INTO devices')).toHaveLength(0);
    expect(find('INSERT INTO users')).toHaveLength(0);
  });

  it('the owner signs in without being in the list', async () => {
    vi.mocked(exchangeCode).mockResolvedValue({ id: OWNER, username: 'owner' });
    const res = await GET(req());
    expect(await res.text()).toContain('Signed in.');
    expect(find('INSERT INTO devices')).toHaveLength(1);
  });

  it('an owner lookup failure denies a user who is not in the list', async () => {
    vi.mocked(ownerId).mockResolvedValue(null);
    vi.mocked(exchangeCode).mockResolvedValue({ id: OWNER, username: 'owner' });
    expect(await (await GET(req())).text()).toContain('This account is not allowed yet.');
  });
});
