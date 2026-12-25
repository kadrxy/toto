import { createHash } from 'node:crypto';
import { afterEach, beforeAll, beforeEach, describe, expect, it, vi } from 'vitest';
import { fakeSql } from './fake-sql.js';

vi.mock('../lib/db.js', () => ({ ensureSchema: vi.fn(async () => {}), sql: vi.fn() }));
vi.mock('../lib/discord.js', () => ({ ownerId: vi.fn(), post: vi.fn(async () => {}) }));
vi.mock('@vercel/functions', () => ({ waitUntil: vi.fn() }));
// The preview refresh is only recorded here (it has its own tests); the link check and the lock run for real.
vi.mock('../lib/profile.js', async (importOriginal) => ({
  ...(await importOriginal<typeof import('../lib/profile.js')>()),
  refreshProfile: vi.fn(async () => {}),
}));

import { waitUntil } from '@vercel/functions';
import { POST } from '../api/interactions.js';
import { COMMANDS, COMMANDS_VERSION, USER_ALLOW, USER_REMOVE } from '../lib/commands.js';
import { ensureSchema, sql } from '../lib/db.js';
import { ownerId, post } from '../lib/discord.js';
import {
  msgAllowed,
  msgDisallowed,
  replyAllowed,
  replyAlreadyAllowed,
  replyDisallowed,
  replyList,
  replyNotAllowedBefore,
  replyOwnerAlways,
  replyOwnerKept,
  replyProfileSaved,
  withProfile,
} from '../lib/messages.js';
import { refreshProfile } from '../lib/profile.js';
import { hexBytes, verifyInteraction } from '../lib/signature.js';

const OWNER = '999999999999999999';
const USER = '123456789012345678';
const OTHER = '223456789012345678';
const SLUG = 'https://outlasttrialsstats.com/@Kadrxy';
const GUID = '0f8fad5b-d9cb-469f-a165-70867728950e';

let keys: CryptoKeyPair;
let otherKeys: CryptoKeyPair;
let publicHex: string;

const hex = (b: ArrayBuffer) => Buffer.from(b).toString('hex');
const now = () => String(Math.floor(Date.now() / 1000));

async function signed(payload: unknown, opts: { ts?: string; key?: CryptoKey; body?: string; headers?: Record<string, string | null> } = {}) {
  const body = opts.body ?? JSON.stringify(payload);
  const ts = opts.ts ?? now();
  const sig = hex(await crypto.subtle.sign('Ed25519', opts.key ?? keys.privateKey, new TextEncoder().encode(ts + body)));
  const headers: Record<string, string> = {};
  const all: Record<string, string | null> = { 'x-signature-ed25519': sig, 'x-signature-timestamp': ts, 'content-type': 'application/json', ...opts.headers };
  for (const [k, v] of Object.entries(all)) if (v !== null) headers[k] = v;
  return new Request('https://srv.test/api/interactions', { method: 'POST', headers, body });
}

const call = async (payload: unknown, opts?: Parameters<typeof signed>[1]) => {
  const res = await POST(await signed(payload, opts));
  return { status: res.status, body: (await res.json()) as { type?: number; data?: Record<string, unknown> } };
};

const ephemeral = (content: string) => ({ type: 4, data: { content, flags: 64, allowed_mentions: { parse: [] } } });

// Interaction payloads as Discord sends them (only the fields the endpoint reads, plus some noise).
const actorIn = (id: string, dm = false) => (dm ? { user: { id } } : { member: { user: { id }, roles: [] }, guild_id: '42424242' });
const slash = (actor: string, sub: string, target?: string, dm = false) => ({
  type: 2,
  application_id: '77777',
  ...actorIn(actor, dm),
  data: { type: 1, name: 'izin', options: [{ type: 1, name: sub, ...(target ? { options: [{ type: 6, name: 'kişi', value: target }] } : {}) }] },
});
/** `/izin <sub> kişi:<target> link:<link>` with the resolved user Discord sends for a USER option. */
const slashLink = (actor: string, sub: string, target: string, link: unknown, resolved: Record<string, unknown> = {}) => ({
  type: 2,
  ...actorIn(actor),
  data: {
    type: 1,
    name: 'izin',
    options: [{ type: 1, name: sub, options: [{ type: 6, name: 'kişi', value: target }, { type: 3, name: 'link', value: link }] }],
    resolved: { users: { [target]: { id: target, username: 'veli_42', global_name: 'Veli', ...resolved } } },
  },
});
const userCmd = (actor: string, name: string, target: string) => ({ type: 2, ...actorIn(actor), data: { type: 2, name, target_id: target } });
const press = (actor: string, customId: string) => ({ type: 3, ...actorIn(actor), data: { component_type: 2, custom_id: customId } });

let allowed: string[];
let failDb: boolean;
let profiles: Map<string, { name: string; url: string; locked: boolean }>;

beforeAll(async () => {
  keys = (await crypto.subtle.generateKey({ name: 'Ed25519' }, true, ['sign', 'verify'])) as CryptoKeyPair;
  otherKeys = (await crypto.subtle.generateKey({ name: 'Ed25519' }, true, ['sign', 'verify'])) as CryptoKeyPair;
  publicHex = hex(await crypto.subtle.exportKey('raw', keys.publicKey));
});

beforeEach(() => {
  vi.stubEnv('DISCORD_PUBLIC_KEY', publicHex);
  allowed = [];
  failDb = false;
  profiles = new Map();
  const fake = fakeSql((text, v) => {
    if (failDb) throw new Error('db down');
    const id = v[0] as string;
    if (text.startsWith('INSERT INTO allowed')) {
      if (allowed.includes(id)) return [];
      allowed.push(id);
      return [{ discord_id: id }];
    }
    if (text.startsWith('DELETE FROM allowed')) {
      if (!allowed.includes(id)) return [];
      allowed = allowed.filter((x) => x !== id);
      return [{ discord_id: id }];
    }
    if (text.startsWith('SELECT discord_id FROM allowed')) return allowed.map((discord_id) => ({ discord_id }));
    if (text.startsWith('INSERT INTO users (discord_id, name, profile_url, profile_locked)')) {
      expect(text).toContain('ON CONFLICT (discord_id) DO UPDATE SET profile_url = EXCLUDED.profile_url, profile_locked = true, game_checked_at = NULL');
      const [, name, url] = v as string[];
      profiles.set(id, { name: profiles.get(id)?.name ?? name, url, locked: true });
      return [];
    }
    throw new Error(`unexpected SQL: ${text}`);
  });
  vi.mocked(sql).mockReturnValue(fake.q);
  vi.mocked(ownerId).mockReset();
  vi.mocked(ownerId).mockResolvedValue(OWNER);
  vi.mocked(post).mockReset();
  vi.mocked(post).mockResolvedValue(undefined);
  vi.mocked(waitUntil).mockClear();
  vi.mocked(ensureSchema).mockClear();
  vi.mocked(refreshProfile).mockClear();
});
afterEach(() => vi.unstubAllEnvs());

const button = (content: string) => ({ type: 7, data: { content, components: [], allowed_mentions: { parse: [] } } });

describe('signature', () => {
  it('good: PING answers PONG', async () => {
    expect(await call({ type: 1 })).toEqual({ status: 200, body: { type: 1 } });
  });
  it('upper-case hex is accepted', async () => {
    const req = await signed({ type: 1 });
    const h = new Headers(req.headers);
    h.set('x-signature-ed25519', h.get('x-signature-ed25519')!.toUpperCase());
    vi.stubEnv('DISCORD_PUBLIC_KEY', publicHex.toUpperCase());
    expect((await POST(new Request(req.url, { method: 'POST', headers: h, body: '{"type":1}' }))).status).toBe(200);
  });
  it('bad: another body, another key, another timestamp', async () => {
    const good = await signed({ type: 1 });
    const tampered = new Request(good.url, { method: 'POST', headers: good.headers, body: '{"type":1 }' });
    expect((await POST(tampered)).status).toBe(401);
    expect((await call({ type: 1 }, { key: otherKeys.privateKey })).status).toBe(401);
    const t = Number(now());
    const req = await signed({ type: 1 }, { ts: String(t) });
    const h = new Headers(req.headers);
    h.set('x-signature-timestamp', String(t - 1));
    expect((await POST(new Request(req.url, { method: 'POST', headers: h, body: '{"type":1}' }))).status).toBe(401);
  });
  it('missing headers', async () => {
    expect((await call({ type: 1 }, { headers: { 'x-signature-ed25519': null } })).status).toBe(401);
    expect((await call({ type: 1 }, { headers: { 'x-signature-timestamp': null } })).status).toBe(401);
  });
  it('stale or future timestamps beyond 5 minutes', async () => {
    const t = Number(now());
    expect((await call({ type: 1 }, { ts: String(t - 301) })).status).toBe(401);
    expect((await call({ type: 1 }, { ts: String(t + 301) })).status).toBe(401);
    expect((await call({ type: 1 }, { ts: String(t - 290) })).status).toBe(200);
  });
  it('malformed timestamps', async () => {
    for (const ts of ['', 'abc', '-1', `${now()}.5`, ` ${now()}`]) {
      expect((await call({ type: 1 }, { ts })).status, ts).toBe(401);
    }
  });
  it('malformed, missing or foreign key', async () => {
    for (const key of ['', 'zz', publicHex.slice(2), `${publicHex}00`, `${publicHex.slice(0, 62)}zz`]) {
      vi.stubEnv('DISCORD_PUBLIC_KEY', key);
      expect((await call({ type: 1 })).status, key).toBe(401);
    }
    vi.stubEnv('DISCORD_PUBLIC_KEY', undefined);
    expect((await call({ type: 1 })).status).toBe(401);
    vi.stubEnv('DISCORD_PUBLIC_KEY', hex(await crypto.subtle.exportKey('raw', otherKeys.publicKey)));
    expect((await call({ type: 1 })).status).toBe(401);
  });
  it('non-hex or wrong-length signatures', async () => {
    for (const sig of ['zz'.repeat(64), 'ab'.repeat(63), 'ab'.repeat(65), '']) {
      expect((await call({ type: 1 }, { headers: { 'x-signature-ed25519': sig } })).status, sig).toBe(401);
    }
  });
  it('verifyInteraction and hexBytes directly', async () => {
    const body = '{"type":1}';
    const ts = now();
    const sig = hex(await crypto.subtle.sign('Ed25519', keys.privateKey, new TextEncoder().encode(ts + body)));
    expect(await verifyInteraction(publicHex, sig, ts, body, Date.now())).toBe(true);
    expect(await verifyInteraction(publicHex, sig, ts, body, Date.now() + 301_000)).toBe(false);
    expect(await verifyInteraction(publicHex, sig, null, body, Date.now())).toBe(false);
    expect([...hexBytes('00ff10')!]).toEqual([0, 255, 16]);
    expect(hexBytes('abc')).toBeNull();
    expect(hexBytes('0g')).toBeNull();
  });
  it('a signed body that is not an interaction is 400', async () => {
    expect((await call(null, { body: 'not json' })).status).toBe(400);
    expect((await call('x')).status).toBe(400);
    expect((await call({ type: 4 })).status).toBe(400);
  });
});

describe('owner only', () => {
  const actions = (actor: string) => [
    slash(actor, 'ver', OTHER),
    slash(actor, 'al', OTHER),
    slash(actor, 'liste'),
    slashLink(actor, 'ver', OTHER, SLUG),
    slashLink(actor, 'profil', OTHER, SLUG),
    userCmd(actor, 'Katkı izni ver', OTHER),
    userCmd(actor, 'Katkı iznini al', OTHER),
    press(actor, `allow:${OTHER}`),
  ];
  it('every action refuses a non-owner and changes nothing', async () => {
    allowed = [OTHER];
    for (const a of actions(USER)) expect(await call(a)).toEqual({ status: 200, body: ephemeral('Bu komut sadece uygulama sahibine açık.') });
    expect(allowed).toEqual([OTHER]);
    expect(profiles.size).toBe(0);
    expect(post).not.toHaveBeenCalled();
    expect(waitUntil).not.toHaveBeenCalled();
  });
  it('a failed owner lookup refuses everyone with the error text, changing nothing', async () => {
    vi.mocked(ownerId).mockResolvedValue(null);
    for (const a of actions(OWNER)) expect((await call(a)).body).toEqual(ephemeral('Bir hata oldu. Tekrar dene.'));
    expect(allowed).toEqual([]);
    expect(post).not.toHaveBeenCalled();
  });
  it('a payload without an actor is refused', async () => {
    expect((await call({ type: 2, data: { type: 1, name: 'izin', options: [{ type: 1, name: 'liste' }] } })).body).toEqual(
      ephemeral('Bu komut sadece uygulama sahibine açık.'),
    );
  });
  it('the owner may act from a DM (user instead of member)', async () => {
    expect((await call(slash(OWNER, 'ver', USER, true))).body).toEqual(ephemeral(`<@${USER}> için katkı izni verildi`));
    expect(allowed).toEqual([USER]);
  });
});

describe('owner actions', () => {
  it('/izin ver adds and posts; again is a no-op', async () => {
    expect((await call(slash(OWNER, 'ver', USER))).body).toEqual(ephemeral(`<@${USER}> için katkı izni verildi`));
    expect(allowed).toEqual([USER]);
    expect(post).toHaveBeenCalledWith('DISCORD_LOG_CHANNEL_ID', msgAllowed(OWNER, USER));
    expect(msgAllowed(OWNER, USER)).toBe(`<@${OWNER}> <@${USER}> için izin verdi`);
    expect((await call(slash(OWNER, 'ver', USER))).body).toEqual(ephemeral(`<@${USER}> için katkı izni zaten var`));
    expect(post).toHaveBeenCalledTimes(1);
  });
  it('/izin ver on the owner answers the owner text, adds the owner row (outage cover) and posts nothing', async () => {
    expect((await call(slash(OWNER, 'ver', OWNER))).body).toEqual(ephemeral(`<@${OWNER}> uygulamanın sahibi, katkı izni her zaman var`));
    expect(allowed).toEqual([OWNER]);
    expect((await call(slash(OWNER, 'ver', OWNER))).body).toEqual(ephemeral(`<@${OWNER}> uygulamanın sahibi, katkı izni her zaman var`));
    expect(allowed).toEqual([OWNER]);
    expect(post).not.toHaveBeenCalled();
  });
  it('/izin al removes and posts; again says not allowed', async () => {
    allowed = [USER];
    expect((await call(slash(OWNER, 'al', USER))).body).toEqual(ephemeral(`<@${USER}> için katkı izni alındı`));
    expect(allowed).toEqual([]);
    expect(post).toHaveBeenCalledWith('DISCORD_LOG_CHANNEL_ID', msgDisallowed(OWNER, USER));
    expect(msgDisallowed(OWNER, USER)).toBe(`<@${OWNER}> <@${USER}> için izni aldı`);
    expect((await call(slash(OWNER, 'al', USER))).body).toEqual(ephemeral(`<@${USER}> için katkı izni zaten yok`));
    expect(post).toHaveBeenCalledTimes(1);
  });
  it('/izin al on the owner is refused', async () => {
    allowed = [OWNER];
    expect((await call(slash(OWNER, 'al', OWNER))).body).toEqual(ephemeral('Uygulama sahibinin katkı izni alınamaz.'));
    expect(allowed).toEqual([OWNER]);
    expect(post).not.toHaveBeenCalled();
  });
  it('/izin liste lists mentions, empty, and cut to 1900 characters at a whole line', async () => {
    expect((await call(slash(OWNER, 'liste'))).body).toEqual(ephemeral('Katkı izni olan kimse yok.'));
    allowed = [USER, OTHER];
    expect((await call(slash(OWNER, 'liste'))).body).toEqual(ephemeral(`Katkı izni olanlar (2):\n<@${USER}>\n<@${OTHER}>`));
    allowed = Array.from({ length: 200 }, (_, i) => String(100000000000000000n + BigInt(i)));
    const content = (await call(slash(OWNER, 'liste'))).body.data!.content as string;
    expect(content.length).toBeLessThanOrEqual(1900);
    expect(content.startsWith('Katkı izni olanlar (200):\n<@100000000000000000>')).toBe(true);
    expect(content.endsWith('>')).toBe(true);
  });
  it('user commands Katkı izni ver and Katkı iznini al', async () => {
    expect((await call(userCmd(OWNER, 'Katkı izni ver', USER))).body).toEqual(ephemeral(`<@${USER}> için katkı izni verildi`));
    expect(allowed).toEqual([USER]);
    expect((await call(userCmd(OWNER, 'Katkı iznini al', USER))).body).toEqual(ephemeral(`<@${USER}> için katkı izni alındı`));
    expect(allowed).toEqual([]);
    expect((await call(userCmd(OWNER, 'Katkı iznini al', OWNER))).body).toEqual(ephemeral('Uygulama sahibinin katkı izni alınamaz.'));
  });
  it('an old İzin ver button still grants the permission and answers the new reply; #log gets msgAllowed unchanged', async () => {
    // Denied sign-ins posted this button in #log before 2.2.0; nothing posts it any more, but the old posts still work.
    expect(await call(press(OWNER, `allow:${USER}`))).toEqual({ status: 200, body: button(`<@${USER}> için katkı izni verildi`) });
    expect(allowed).toEqual([USER]);
    expect(post).toHaveBeenCalledWith('DISCORD_LOG_CHANNEL_ID', msgAllowed(OWNER, USER));
    expect(msgAllowed(OWNER, USER)).toBe(`<@${OWNER}> <@${USER}> için izin verdi`);
    // A second press (already allowed) edits the same way and posts nothing more.
    expect((await call(press(OWNER, `allow:${USER}`))).body).toEqual(button(`<@${USER}> için katkı izni verildi`));
    expect(post).toHaveBeenCalledTimes(1);
    // The owner's own id answers the owner text.
    expect((await call(press(OWNER, `allow:${OWNER}`))).body).toEqual(button(`<@${OWNER}> uygulamanın sahibi, katkı izni her zaman var`));
    expect(post).toHaveBeenCalledTimes(1);
  });
  it('bad targets, buttons and names are unknown', async () => {
    for (const p of [
      slash(OWNER, 'ver', 'abc'),
      slash(OWNER, 'ver'),
      slash(OWNER, 'nope', USER),
      userCmd(OWNER, 'Katkı izni ver', '<@1>'),
      userCmd(OWNER, 'Something', USER),
      press(OWNER, `allow:${USER}x`),
      press(OWNER, 'deny:12345'),
      { type: 2, ...actorIn(OWNER), data: { type: 1, name: 'other' } },
      { type: 2, ...actorIn(OWNER) },
    ]) {
      expect((await call(p)).body, JSON.stringify(p)).toEqual(ephemeral('Bilinmeyen komut.'));
    }
    expect(allowed).toEqual([]);
  });
  it('a database failure answers with an error text', async () => {
    failDb = true;
    expect((await call(slash(OWNER, 'ver', USER))).body).toEqual(ephemeral('Bir hata oldu. Tekrar dene.'));
  });
  it('a schema failure answers with an error text', async () => {
    vi.mocked(ensureSchema).mockRejectedValueOnce(new Error('neon asleep'));
    expect((await call(slash(OWNER, 'ver', USER))).body).toEqual(ephemeral('Bir hata oldu. Tekrar dene.'));
    expect(allowed).toEqual([]);
  });
});

describe('profile links', () => {
  /** The refreshes handed to waitUntil, in order. */
  const refreshes = () => vi.mocked(refreshProfile).mock.calls.map((c) => c[0]);
  it('/izin ver with a link allows, posts, locks the page and reads it after the answer', async () => {
    expect((await call(slashLink(OWNER, 'ver', USER, `${SLUG}/`))).body).toEqual(ephemeral(`<@${USER}> için katkı izni verildi, profil kaydedildi`));
    expect(allowed).toEqual([USER]);
    expect(profiles.get(USER)).toEqual({ name: 'Veli', url: SLUG, locked: true });
    expect(post).toHaveBeenCalledWith('DISCORD_LOG_CHANNEL_ID', msgAllowed(OWNER, USER));
    expect(refreshes()).toEqual([USER]);
    expect(vi.mocked(waitUntil).mock.calls.map((c) => c[0])).toContain(vi.mocked(refreshProfile).mock.results[0].value);
    // Already allowed, and the owner: the allow answer as before, the page saved again.
    expect((await call(slashLink(OWNER, 'ver', USER, SLUG))).body).toEqual(ephemeral(`<@${USER}> için katkı izni zaten var, profil kaydedildi`));
    expect((await call(slashLink(OWNER, 'ver', OWNER, SLUG))).body).toEqual(
      ephemeral(`<@${OWNER}> uygulamanın sahibi, katkı izni her zaman var, profil kaydedildi`),
    );
    expect(profiles.get(OWNER)?.url).toBe(SLUG);
    expect(post).toHaveBeenCalledTimes(1);
    expect(refreshes()).toEqual([USER, USER, OWNER]);
  });
  it('/izin profil saves the page only: the GUID lowercased, the slash dropped, the stored name kept', async () => {
    const page = `https://outlasttrialsstats.com/profile/${GUID}`;
    expect((await call(slashLink(OWNER, 'profil', USER, ` https://outlasttrialsstats.com/profile/${GUID.toUpperCase()}/ `))).body).toEqual(
      ephemeral(`<@${USER}> için profil kaydedildi`),
    );
    expect(profiles.get(USER)).toEqual({ name: 'Veli', url: page, locked: true });
    expect(allowed).toEqual([]);
    expect(post).not.toHaveBeenCalled();
    expect(refreshes()).toEqual([USER]);
    await call(slashLink(OWNER, 'profil', USER, SLUG, { global_name: 'Başka' }));
    expect(profiles.get(USER)).toEqual({ name: 'Veli', url: SLUG, locked: true });
  });
  it('a user Discord did not resolve is named from what is there, cleaned', async () => {
    await call(slashLink(OWNER, 'profil', USER, SLUG, { global_name: null, username: 'veli\u0007' }));
    expect(profiles.get(USER)!.name).toBe('veli');
    await call(slashLink(OWNER, 'profil', OTHER, SLUG, { global_name: 5, username: undefined }));
    expect(profiles.get(OTHER)!.name).toBe('bilinmeyen');
  });
  it('a bad link changes nothing, not even the allowlist', async () => {
    for (const link of [
      `${SLUG}?ref=x`,
      `${SLUG}#top`,
      'http://outlasttrialsstats.com/@Kadrxy',
      'https://evil.example/@Kadrxy',
      'https://outlasttrialsstats.com/leaderboard',
      'outlasttrialsstats.com/@Kadrxy',
      '',
      null,
      42,
    ]) {
      for (const sub of ['ver', 'profil']) {
        expect((await call(slashLink(OWNER, sub, USER, link))).body, `${sub} ${String(link)}`).toEqual(
          ephemeral('Bağlantı geçersiz: outlasttrialsstats.com/@ad ya da outlasttrialsstats.com/profile/kimlik olmalı.'),
        );
      }
    }
    // /izin profil without a link at all.
    expect((await call(slash(OWNER, 'profil', USER))).body.data!.content).toMatch(/^Bağlantı geçersiz/);
    expect(allowed).toEqual([]);
    expect(profiles.size).toBe(0);
    expect(post).not.toHaveBeenCalled();
    expect(waitUntil).not.toHaveBeenCalled();
  });
  it('a bad target is unknown; a database failure is the error text', async () => {
    expect((await call(slashLink(OWNER, 'profil', 'abc', SLUG))).body).toEqual(ephemeral('Bilinmeyen komut.'));
    expect((await call(slash(OWNER, 'profil'))).body).toEqual(ephemeral('Bilinmeyen komut.'));
    failDb = true;
    expect((await call(slashLink(OWNER, 'profil', USER, SLUG))).body).toEqual(ephemeral('Bir hata oldu. Tekrar dene.'));
    expect(refreshProfile).not.toHaveBeenCalled();
  });
});

describe('the 3-second deadline', () => {
  it('answers without waiting for the #log post, which goes to waitUntil', async () => {
    const hanging = new Promise<void>(() => {});
    vi.mocked(post).mockReturnValue(hanging);
    for (const p of [slash(OWNER, 'ver', USER), slash(OWNER, 'al', USER), press(OWNER, `allow:${OTHER}`)]) {
      expect((await call(p)).status).toBe(200);
    }
    expect(post).toHaveBeenNthCalledWith(1, 'DISCORD_LOG_CHANNEL_ID', msgAllowed(OWNER, USER));
    expect(post).toHaveBeenNthCalledWith(2, 'DISCORD_LOG_CHANNEL_ID', msgDisallowed(OWNER, USER));
    expect(post).toHaveBeenNthCalledWith(3, 'DISCORD_LOG_CHANNEL_ID', msgAllowed(OWNER, OTHER));
    expect(vi.mocked(waitUntil).mock.calls).toEqual([[hanging], [hanging], [hanging]]);
  });
  it('starts the schema before the owner lookup has answered', async () => {
    let release!: (v: string) => void;
    vi.mocked(ownerId).mockReturnValue(new Promise((r) => (release = r)));
    const pending = call(slash(OWNER, 'liste'));
    await vi.waitFor(() => expect(ownerId).toHaveBeenCalled());
    expect(ensureSchema).toHaveBeenCalledTimes(1);
    release(OWNER);
    expect((await pending).body).toEqual(ephemeral('Katkı izni olan kimse yok.'));
  });
});

describe('command set', () => {
  it('slash izin with ver/al/liste/profil, user commands, user install everywhere', () => {
    expect(COMMANDS.map((c) => [c.type, c.name])).toEqual([[1, 'izin'], [2, 'Katkı izni ver'], [2, 'Katkı iznini al']]);
    for (const c of COMMANDS) {
      expect(c.integration_types).toEqual([1]);
      expect(c.contexts).toEqual([0, 1, 2]);
    }
    const subs = (COMMANDS[0] as { options: { type: number; name: string; options?: unknown[] }[] }).options;
    expect(subs.map((s) => [s.type, s.name])).toEqual([[1, 'ver'], [1, 'al'], [1, 'liste'], [1, 'profil']]);
    const user = { type: 6, name: 'kişi', description: 'Kişi', required: true };
    const link = (required: boolean) => ({ type: 3, name: 'link', description: 'outlasttrialsstats.com profil bağlantısı', required, max_length: 200 });
    expect(subs[0].options).toEqual([user, link(false)]);
    expect(subs[1].options).toEqual([user]);
    expect(subs[2].options).toBeUndefined();
    expect(subs[3].options).toEqual([user, link(true)]);
  });
  it('commands speak of katkı izni', () => {
    const izin = COMMANDS[0] as { description: string; options: { name: string; description: string }[] };
    expect(izin.description).toBe('The Outlast Trials Overlay katkı izni');
    expect(izin.options.map((o) => [o.name, o.description])).toEqual([
      ['ver', 'Bir kişiye katkı izni ver'],
      ['al', 'Bir kişinin katkı iznini al'],
      ['liste', 'Katkı izni olanları listele'],
      ['profil', 'Bir kişinin Outlast profilini kaydet'],
    ]);
    expect(USER_ALLOW).toBe('Katkı izni ver');
    expect(USER_REMOVE).toBe('Katkı iznini al');
    expect(COMMANDS.slice(1).map((c) => c.name)).toEqual([USER_ALLOW, USER_REMOVE]);
  });
  it('replies speak of katkı izni', () => {
    const m = `<@${USER}>`;
    expect(replyAllowed(USER)).toBe(`${m} için katkı izni verildi`);
    expect(replyAlreadyAllowed(USER)).toBe(`${m} için katkı izni zaten var`);
    expect(replyOwnerAlways(USER)).toBe(`${m} uygulamanın sahibi, katkı izni her zaman var`);
    expect(replyDisallowed(USER)).toBe(`${m} için katkı izni alındı`);
    expect(replyNotAllowedBefore(USER)).toBe(`${m} için katkı izni zaten yok`);
    expect(replyOwnerKept).toBe('Uygulama sahibinin katkı izni alınamaz.');
    expect(replyList([])).toBe('Katkı izni olan kimse yok.');
    expect(replyList([USER, OTHER])).toBe(`Katkı izni olanlar (2):\n<@${USER}>\n<@${OTHER}>`);
    // The profile answers are unchanged.
    expect(withProfile(replyAllowed(USER))).toBe(`${m} için katkı izni verildi, profil kaydedildi`);
    expect(replyProfileSaved(USER)).toBe(`${m} için profil kaydedildi`);
  });
  it('the version is bumped with the set (update both when this fails)', () => {
    const hash = createHash('sha1').update(JSON.stringify(COMMANDS)).digest('hex').slice(0, 12);
    expect({ version: COMMANDS_VERSION, hash }).toEqual({ version: '2.2.0-1', hash: '75e283824b53' });
  });
});
