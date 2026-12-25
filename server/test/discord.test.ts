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
  it('posts the text to the channel with no pings and no components', async () => {
    const f = vi.fn(async () => new Response('{}'));
    vi.stubGlobal('fetch', f);
    const d = await fresh();
    await d.post('DISCORD_LOG_CHANNEL_ID', 'hello');
    const [url, init] = f.mock.calls[0] as unknown as [string, RequestInit];
    expect(url).toBe('https://discord.com/api/v10/channels/55555/messages');
    expect(JSON.parse(init.body as string)).toEqual({ content: 'hello', allowed_mentions: { parse: [] }, flags: 4 });
  });
  it('never throws', async () => {
    vi.stubGlobal('fetch', vi.fn(async () => Promise.reject(new Error('down'))));
    const d = await fresh();
    await expect(d.post('DISCORD_LOG_CHANNEL_ID', 'x')).resolves.toBeUndefined();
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
  it('a success is cached for the life of the instance; a failure only for a minute', async () => {
    vi.useFakeTimers({ toFake: ['Date'] });
    try {
      const fail = app({}, 500);
      vi.stubGlobal('fetch', fail);
      const d = await fresh();
      expect(await d.ownerId()).toBeNull();
      expect(d.knownOwner()).toBeNull();
      const ok = app({ owner: { id: '999999999999999999' } });
      vi.stubGlobal('fetch', ok);
      vi.advanceTimersByTime(d.OWNER_RETRY_MS);
      expect(await d.ownerId()).toBe('999999999999999999');
      expect(await d.ownerId()).toBe('999999999999999999');
      expect(d.knownOwner()).toBe('999999999999999999');
      expect(ok).toHaveBeenCalledTimes(1);
    } finally {
      vi.useRealTimers();
    }
  });

  it('after a failed lookup, ownerId answers null for 60 s without asking Discord, then asks again', async () => {
    vi.useFakeTimers({ toFake: ['Date'] });
    try {
      // A Discord outage: every call would wait for the 5 s timeout.
      const down = vi.fn(async () => Promise.reject(new Error('timeout')));
      vi.stubGlobal('fetch', down);
      const d = await fresh();
      expect(d.OWNER_RETRY_MS).toBe(60_000);
      expect(await d.ownerId()).toBeNull();
      expect(down).toHaveBeenCalledTimes(1);
      vi.advanceTimersByTime(59_999);
      expect(await d.ownerId()).toBeNull();
      expect(await d.ownerId()).toBeNull();
      expect(down).toHaveBeenCalledTimes(1);
      // A reached answer with no usable id is remembered the same way.
      vi.advanceTimersByTime(1);
      const odd = app({ owner: { id: 'x' } });
      vi.stubGlobal('fetch', odd);
      expect(await d.ownerId()).toBeNull();
      expect(odd).toHaveBeenCalledTimes(1);
      expect(await d.ownerId()).toBeNull();
      expect(odd).toHaveBeenCalledTimes(1);
    } finally {
      vi.useRealTimers();
    }
  });

  it('a later success replaces the failure at once', async () => {
    vi.useFakeTimers({ toFake: ['Date'] });
    try {
      vi.stubGlobal('fetch', app({}, 503));
      const d = await fresh();
      expect(await d.ownerId()).toBeNull();
      // /api/health asks Discord itself (lookupOwner is always live) and its success is used at once, within the minute.
      const ok = app({ owner: { id: '999999999999999999' } });
      vi.stubGlobal('fetch', ok);
      vi.advanceTimersByTime(1_000);
      expect(await d.lookupOwner()).toEqual({ reached: true, id: '999999999999999999' });
      expect(await d.ownerId()).toBe('999999999999999999');
      expect(ok).toHaveBeenCalledTimes(1);
    } finally {
      vi.useRealTimers();
    }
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
