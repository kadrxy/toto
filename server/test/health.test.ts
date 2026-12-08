import { afterEach, beforeAll, beforeEach, describe, expect, it, vi } from 'vitest';
import { fakeSql, type Call } from './fake-sql.js';

vi.mock('../lib/db.js', async (orig) => ({ ...(await orig<typeof import('../lib/db.js')>()), ensureSchema: vi.fn(async () => {}), sql: vi.fn() }));

import { GET } from '../api/health.js';
import { COMMANDS, COMMANDS_VERSION } from '../lib/commands.js';
import { sql } from '../lib/db.js';
import { REQUIRED_ENV } from '../lib/health.js';

const OWNER = '999999999999999999';
let publicHex: string;
let meta: Map<string, string>;
let calls: Call[];
let putStatus: number | 'throw';
let appStatus: number;
let appBody: unknown;
let fetchMock: ReturnType<typeof vi.fn>;

const puts = () => fetchMock.mock.calls.filter(([, init]) => (init as RequestInit | undefined)?.method === 'PUT');
const health = async () => (await (await GET()).json()) as Record<string, unknown>;

beforeAll(async () => {
  const keys = (await crypto.subtle.generateKey({ name: 'Ed25519' }, true, ['sign', 'verify'])) as CryptoKeyPair;
  publicHex = Buffer.from(await crypto.subtle.exportKey('raw', keys.publicKey)).toString('hex');
});

beforeEach(() => {
  for (const name of REQUIRED_ENV) vi.stubEnv(name, `test-${name.toLowerCase()}`);
  vi.stubEnv('DISCORD_CLIENT_ID', '77777');
  vi.stubEnv('DISCORD_LOG_CHANNEL_ID', '55555');
  vi.stubEnv('DISCORD_CONTRIB_CHANNEL_ID', '66666');
  vi.stubEnv('GITHUB_REPO', 'o/r');
  vi.stubEnv('PUBLIC_BASE_URL', 'https://srv.test');
  vi.stubEnv('DISCORD_PUBLIC_KEY', publicHex);
  meta = new Map();
  putStatus = 200;
  appStatus = 200;
  appBody = { owner: { id: OWNER } };
  const fake = fakeSql((text, v) => {
    if (text === 'SELECT 1') return [{ '?column?': 1 }];
    if (text.startsWith('SELECT value FROM meta')) return meta.has(v[0] as string) ? [{ value: meta.get(v[0] as string) }] : [];
    if (text.startsWith('INSERT INTO meta')) {
      meta.set(v[0] as string, v[1] as string);
      return [];
    }
    throw new Error(`unexpected SQL: ${text}`);
  });
  calls = fake.calls;
  vi.mocked(sql).mockReturnValue(fake.q);
  fetchMock = vi.fn(async (url: string | URL, init?: RequestInit) => {
    const u = String(url);
    if (init?.method === 'PUT') {
      if (putStatus === 'throw') throw new Error('down');
      return new Response('[]', { status: putStatus });
    }
    if (u.endsWith('/applications/@me')) return new Response(JSON.stringify(appBody), { status: appStatus });
    return new Response('{}', { status: 200 });
  });
  vi.stubGlobal('fetch', fetchMock);
});
afterEach(() => {
  vi.unstubAllEnvs();
  vi.unstubAllGlobals();
});

describe('GET /api/health', () => {
  it('registers the commands when the stored version differs, and stores it on 200', async () => {
    const h = await health();
    expect(h.commands).toBe('ok');
    expect(puts()).toHaveLength(1);
    const [url, init] = puts()[0] as [string, RequestInit];
    expect(url).toBe('https://discord.com/api/v10/applications/77777/commands');
    expect(new Headers(init.headers).get('authorization')).toBe('Bot test-discord_bot_token');
    expect(JSON.parse(init.body as string)).toEqual(COMMANDS);
    expect(meta.get('commands_version')).toBe(COMMANDS_VERSION);
  });

  it('does not register when the stored version is current', async () => {
    meta.set('commands_version', COMMANDS_VERSION);
    expect((await health()).commands).toBe('ok');
    expect(puts()).toHaveLength(0);
    expect(calls.filter((c) => c.text.startsWith('INSERT INTO meta'))).toHaveLength(0);
  });

  it('re-registers an older version', async () => {
    meta.set('commands_version', '0');
    await health();
    expect(puts()).toHaveLength(1);
    expect(meta.get('commands_version')).toBe(COMMANDS_VERSION);
  });

  it('a failed registration stores nothing, reports error and does not fail health', async () => {
    for (const s of [500, 201, 'throw'] as const) {
      putStatus = s;
      const h = await health();
      expect(h.commands, String(s)).toBe('error');
      expect(h.ok, String(s)).toBe(true);
      expect(meta.has('commands_version')).toBe(false);
    }
  });

  it('pending without the database or the Discord variables', async () => {
    vi.stubEnv('DATABASE_URL', '');
    expect((await health()).commands).toBe('pending');
    vi.stubEnv('DATABASE_URL', 'x');
    vi.stubEnv('DISCORD_CLIENT_ID', '');
    expect((await health()).commands).toBe('pending');
    expect(puts()).toHaveLength(0);
  });

  it('reports public_key and owner, never the role, and ok needs both', async () => {
    const h = await health();
    expect(h).toMatchObject({ ok: true, db: 'ok', discord: 'ok', channels: 'ok', github: 'ok', public_key: true, owner: true });
    expect(Object.keys(h)).toEqual(['ok', 'env', 'db', 'discord', 'channels', 'github', 'public_key', 'owner', 'commands']);
    expect(JSON.stringify(h)).not.toMatch(/ROLE|GUILD|role/);
    expect(fetchMock.mock.calls.some(([u]) => String(u).includes('/guilds/'))).toBe(false);

    vi.stubEnv('DISCORD_PUBLIC_KEY', 'not-a-key');
    expect(await health()).toMatchObject({ ok: false, public_key: false, owner: true });

    vi.stubEnv('DISCORD_PUBLIC_KEY', publicHex);
    appStatus = 401;
    expect(await health()).toMatchObject({ ok: false, discord: 'error', owner: false });

    appStatus = 200;
    appBody = { team: { owner_user_id: OWNER } };
    expect(await health()).toMatchObject({ ok: true, owner: true });
  });

  it('never shows a value', async () => {
    const text = JSON.stringify(await health());
    for (const name of REQUIRED_ENV) expect(text).not.toContain(`test-${name.toLowerCase()}`);
    expect(text).not.toContain(publicHex);
  });
});
