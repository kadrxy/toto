import { beforeEach, describe, expect, it, vi } from 'vitest';
import { fakeSql, type Call } from './fake-sql.js';

vi.mock('../lib/db.js', () => ({ ensureSchema: vi.fn(async () => {}), sql: vi.fn() }));
vi.mock('../lib/auth.js', () => ({ authenticate: vi.fn() }));
vi.mock('../lib/discord.js', () => ({ ownerId: vi.fn(), post: vi.fn(async () => {}) }));
vi.mock('../lib/store.js', () => ({
  mergedCodes: vi.fn(async () => []),
  recordConfirm: vi.fn(async () => {}),
  setVote: vi.fn(async () => {}),
  firstWrongMark: vi.fn(async () => true),
  votesOn: vi.fn(async () => ({ up: 0, down: 1 })),
  withdrawOwn: vi.fn(async () => ({ removed: 1, added: 1 })),
}));

import { POST } from '../api/contribute.js';
import { authenticate, type AuthUser } from '../lib/auth.js';
import { sql } from '../lib/db.js';
import { ownerId, post } from '../lib/discord.js';
import { mayContribute, notContributor } from '../lib/permission.js';
import * as store from '../lib/store.js';

const OWNER = '999999999999999999';
const USER = '123456789012345678';
const OTHER = '223456789012345678';

const NEW = { trial: 'RES_MT01', seed: '1001', code: '714' };
const CONFIRM = { trial: 'RES_MT01', seed: '2002', code: 'ABC' };
const VOTE = { trial: 'RES_MT01', seed: '2002', code: 'ABC', vote: 'down' };
const WITHDRAW = { trial: 'RES_MT01', seed: '2002' };
const WITHDRAW_ALL = { all: true };

let calls: Call[];

const as = (id: string, allowed: boolean) => {
  const user: AuthUser = { id, name: 'n', allowed };
  vi.mocked(authenticate).mockResolvedValue({ ok: true, user });
  return user;
};

async function send(body: unknown, op?: string) {
  const req = new Request(`https://x.test/api/contribute${op ? `?op=${op}` : ''}`, { method: 'POST', body: JSON.stringify(body) });
  const res = await POST(req);
  return { status: res.status, body: (await res.json()) as unknown, bodyRead: req.bodyUsed };
}

const storeCalls = () =>
  [store.mergedCodes, store.recordConfirm, store.setVote, store.firstWrongMark, store.votesOn, store.withdrawOwn]
    .reduce((n, f) => n + vi.mocked(f).mock.calls.length, 0);

const REFUSED = { status: 403, body: { ok: false, reason: 'not-contributor' }, bodyRead: false };

beforeEach(() => {
  vi.clearAllMocks();
  const fake = fakeSql((text) => {
    if (text.startsWith('SELECT count(*)::int AS n FROM contributions')) return [{ n: 0 }];
    if (text.startsWith('INSERT INTO contributions')) return [];
    throw new Error(`unexpected SQL: ${text}`);
  });
  calls = fake.calls;
  vi.mocked(sql).mockReturnValue(fake.q);
  vi.mocked(ownerId).mockResolvedValue(OWNER);
  // An entry by someone else to confirm or vote on.
  vi.mocked(store.mergedCodes).mockResolvedValue([{ trial: 'RES_MT01', seed: '2002', code: 'ABC', discordId: OTHER }]);
});

describe('the contributor permission', () => {
  it('mayContribute: an allowed row, else the owner; notContributor is the 403', async () => {
    expect(await mayContribute({ id: USER, name: 'n', allowed: true })).toBe(true);
    expect(ownerId).not.toHaveBeenCalled();
    expect(await mayContribute({ id: OWNER, name: 'n', allowed: false })).toBe(true);
    expect(await mayContribute({ id: USER, name: 'n', allowed: false })).toBe(false);
    const res = notContributor();
    expect(res.status).toBe(403);
    expect(await res.json()).toEqual({ ok: false, reason: 'not-contributor' });
  });

  it('a non-contributor gets 403 not-contributor for a new code, a confirm and a vote; nothing read, written or posted', async () => {
    as(USER, false);
    for (const b of [NEW, CONFIRM, VOTE]) expect(await send(b), JSON.stringify(b)).toEqual(REFUSED);
    expect(calls).toHaveLength(0);
    expect(storeCalls()).toBe(0);
    expect(post).not.toHaveBeenCalled();
  });

  it('a non-contributor gets 403 not-contributor for a withdrawal and withdraw-all; nothing removed or posted', async () => {
    as(USER, false);
    for (const b of [WITHDRAW, WITHDRAW_ALL]) expect(await send(b, 'withdraw'), JSON.stringify(b)).toEqual(REFUSED);
    expect(calls).toHaveLength(0);
    expect(store.withdrawOwn).not.toHaveBeenCalled();
    expect(post).not.toHaveBeenCalled();
  });

  it('the owner writes without an allowed row', async () => {
    as(OWNER, false);
    expect(await send(NEW)).toEqual({ status: 200, body: { status: 'added' }, bodyRead: true });
    expect(calls.filter((c) => c.text.startsWith('INSERT INTO contributions'))).toHaveLength(1);
    expect(await send(CONFIRM)).toEqual({ status: 200, body: { status: 'same' }, bodyRead: true });
    expect(store.recordConfirm).toHaveBeenCalledTimes(1);
    expect(await send(VOTE)).toEqual({ status: 200, body: { status: 'voted', up: 0, down: 1 }, bodyRead: true });
    expect(await send(WITHDRAW_ALL, 'withdraw')).toEqual({ status: 200, body: { ok: true, removed: 1 }, bodyRead: true });
    expect(store.withdrawOwn).toHaveBeenCalledWith(OWNER, null);
    expect(post).toHaveBeenCalledTimes(3);
  });

  it('an allowed row writes as before', async () => {
    as(USER, true);
    expect(await send(NEW)).toEqual({ status: 200, body: { status: 'added' }, bodyRead: true });
    expect(await send(CONFIRM)).toEqual({ status: 200, body: { status: 'same' }, bodyRead: true });
    expect(store.setVote).toHaveBeenCalledWith(USER, expect.objectContaining({ seed: '2002' }), 1);
    expect(await send(VOTE)).toEqual({ status: 200, body: { status: 'voted', up: 0, down: 1 }, bodyRead: true });
    expect(await send(WITHDRAW, 'withdraw')).toEqual({ status: 200, body: { ok: true, removed: 1 }, bodyRead: true });
    expect(store.withdrawOwn).toHaveBeenCalledWith(USER, { all: false, trial: 'RES_MT01', seed: '2002' });
    expect(post).toHaveBeenCalledTimes(3);
    // The allowed row decides alone: the owner is never asked.
    expect(ownerId).not.toHaveBeenCalled();
  });

  it('a failed owner lookup is not the owner: 403 for a user without a row', async () => {
    as(OWNER, false);
    vi.mocked(ownerId).mockResolvedValue(null);
    expect(await send(NEW)).toEqual(REFUSED);
    expect(await send(WITHDRAW_ALL, 'withdraw')).toEqual(REFUSED);
    vi.mocked(ownerId).mockRejectedValue(new Error('discord down'));
    expect(await send(VOTE)).toEqual(REFUSED);
    expect(await mayContribute({ id: OWNER, name: 'n', allowed: false })).toBe(false);
    expect(calls).toHaveLength(0);
    expect(storeCalls()).toBe(0);
    expect(post).not.toHaveBeenCalled();
  });

  it('signed out stays the 401 and never asks for the owner', async () => {
    vi.mocked(authenticate).mockImplementation(async () => ({ ok: false, response: new Response('{"ok":false,"reason":"signed-out"}', { status: 401 }) }));
    expect((await send(NEW)).status).toBe(401);
    expect((await send(WITHDRAW_ALL, 'withdraw')).status).toBe(401);
    expect(ownerId).not.toHaveBeenCalled();
  });
});
