import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';

const fresh = async () => {
  vi.resetModules();
  return import('../lib/discord.js');
};

beforeEach(() => {
  vi.stubEnv('DISCORD_BOT_TOKEN', 'test-bot-token');
  vi.stubEnv('PUBLIC_BASE_URL', 'https://srv.test');
  vi.stubEnv('DISCORD_LOG_CHANNEL_ID', '55555');
  vi.stubEnv('DISCORD_CLIENT_ID', '77777');
});
afterEach(() => {
  vi.unstubAllEnvs();
  vi.unstubAllGlobals();
});

describe('post', () => {
  it('one button row when a button is given', async () => {
    const f = vi.fn(async () => new Response('{}'));
    vi.stubGlobal('fetch', f);
    const d = await fresh();
    await d.post('DISCORD_LOG_CHANNEL_ID', 'hello', { label: 'İzin ver', customId: 'allow:12345' });
    const [url, init] = f.mock.calls[0] as unknown as [string, RequestInit];
    expect(url).toBe('https://discord.com/api/v10/channels/55555/messages');
    expect(JSON.parse(init.body as string)).toEqual({
      content: 'hello',
      allowed_mentions: { parse: [] },
      flags: 4,
      components: [{ type: 1, components: [{ type: 2, style: 3, label: 'İzin ver', custom_id: 'allow:12345' }] }],
    });
  });
  it('no components without a button', async () => {
    const f = vi.fn(async () => new Response('{}'));
    vi.stubGlobal('fetch', f);
    const d = await fresh();
    await d.post('DISCORD_LOG_CHANNEL_ID', 'hello');
    const [, init] = f.mock.calls[0] as unknown as [string, RequestInit];
    expect(JSON.parse(init.body as string)).toEqual({ content: 'hello', allowed_mentions: { parse: [] }, flags: 4 });
  });
  it('never throws', async () => {
    vi.stubGlobal('fetch', vi.fn(async () => Promise.reject(new Error('down'))));
    const d = await fresh();
    await expect(d.post('DISCORD_LOG_CHANNEL_ID', 'x', { label: 'a', customId: 'b' })).resolves.toBeUndefined();
  });
});

describe('owner lookup', () => {
  const app = (body: unknown, status = 200) => vi.fn(async () => new Response(JSON.stringify(body), { status }));

  it('reads owner.id with the bot token', async () => {
    const f = app({ owner: { id: '999999999999999999' } });
    vi.stubGlobal('fetch', f);
    const d = await fresh();
    expect(await d.lookupOwner()).toEqual({ reached: true, id: '999999999999999999' });
    const [url, init] = f.mock.calls[0] as unknown as [string, RequestInit];
    expect(url).toBe('https://discord.com/api/v10/applications/@me');
    expect(new Headers(init.headers).get('authorization')).toBe('Bot test-bot-token');
  });
  it('a team owner wins over owner.id', async () => {
    vi.stubGlobal('fetch', app({ team: { owner_user_id: '888888888888888888' }, owner: { id: '111111111111111111' } }));
    expect((await (await fresh()).lookupOwner()).id).toBe('888888888888888888');
  });
  it('failures and malformed ids give null', async () => {
    vi.stubGlobal('fetch', app({}, 401));
    expect(await (await fresh()).lookupOwner()).toEqual({ reached: false, id: null });
    vi.stubGlobal('fetch', app({ owner: { id: '<@everyone>' } }));
    expect(await (await fresh()).lookupOwner()).toEqual({ reached: true, id: null });
    vi.stubGlobal('fetch', vi.fn(async () => Promise.reject(new Error('timeout'))));
    expect(await (await fresh()).ownerId()).toBeNull();
  });
  it('a success is cached; a failure is not', async () => {
    const fail = app({}, 500);
    vi.stubGlobal('fetch', fail);
    const d = await fresh();
    expect(await d.ownerId()).toBeNull();
    expect(d.knownOwner()).toBeNull();
    const ok = app({ owner: { id: '999999999999999999' } });
    vi.stubGlobal('fetch', ok);
    expect(await d.ownerId()).toBe('999999999999999999');
    expect(await d.ownerId()).toBe('999999999999999999');
    expect(d.knownOwner()).toBe('999999999999999999');
    expect(ok).toHaveBeenCalledTimes(1);
  });
});

describe('registerCommands', () => {
  it('PUTs the set to the application commands and is true only on 200', async () => {
    const f = vi.fn(async () => new Response('[]', { status: 200 }));
    vi.stubGlobal('fetch', f);
    const d = await fresh();
    expect(await d.registerCommands([{ name: 'x' }])).toBe(true);
    const [url, init] = f.mock.calls[0] as unknown as [string, RequestInit];
    expect(url).toBe('https://discord.com/api/v10/applications/77777/commands');
    expect(init.method).toBe('PUT');
    expect(JSON.parse(init.body as string)).toEqual([{ name: 'x' }]);
    vi.stubGlobal('fetch', vi.fn(async () => new Response('{}', { status: 201 })));
    expect(await d.registerCommands([])).toBe(false);
    vi.stubGlobal('fetch', vi.fn(async () => Promise.reject(new Error('down'))));
    expect(await d.registerCommands([])).toBe(false);
  });
});
