import { beforeEach, describe, expect, it, vi } from 'vitest';
import { fakeSql } from './fake-sql.js';

vi.mock('../lib/db.js', () => ({ OWNER_ID_KEY: 'owner_id', ensureSchema: vi.fn(async () => {}), sql: vi.fn() }));
vi.mock('../lib/auth.js', () => ({ authenticate: vi.fn() }));
vi.mock('../lib/discord.js', () => ({ knownOwner: vi.fn(), ownerId: vi.fn(), post: vi.fn(async () => {}) }));
vi.mock('../lib/github.js', () => ({ latestRelease: vi.fn(async () => null) }));
// The session's profile work runs after the answer; here it is only recorded.
vi.mock('@vercel/functions', () => ({ waitUntil: vi.fn() }));

import { GET as codesGET } from '../api/codes.js';
import { POST as contributePOST } from '../api/contribute.js';
import { GET as sessionGET } from '../api/session.js';
import { authenticate } from '../lib/auth.js';
import { buildCodes, cardOf, codesVersion, contributorsOf, creditedIds, pickBaseEntries, pickCredits, tally, type AddedRow, type CodesAnswer, type CodesEntry, type OwnerPerson, type Person, type VoteRow } from '../lib/community.js';
import archive from '../data/community.json' with { type: 'json' };
import { sql } from '../lib/db.js';
import { knownOwner, ownerId, post } from '../lib/discord.js';
import { msgVotedWrong, msgWithdrew, msgWithdrewAll } from '../lib/messages.js';

const ME = '123456789012345678';
const OTHER = '223456789012345678';
const THIRD = '323456789012345678';
const OWNER = '999999999999999999';
// The bundled archive: 3686 codes, 170 of them credited to the one person who sent them, the rest the owner's.
const CREDITED = 170;
const OWNED = 3686 - CREDITED;
// That person, as the contributors list shows them while they have no users row (the name the archive gives them).
const CREDITED_ROW = { name: pickCredits(archive).get(creditedIds(pickBaseEntries(archive))[0])!, count: CREDITED };

// ---------------------------------------------------------------------------------------------- pure

describe('buildCodes', () => {
  const base = [{ trial: 'RES_MT01', seed: '1001', code: '714' }];
  const added = (trial: string, seed: string, code: string, discord_id: string, name: string | null): AddedRow => ({ trial, seed, code, discord_id, name });
  const vote = (discord_id: string, trial: string, seed: string, code: string, v: number): VoteRow => ({ discord_id, trial, seed, code, vote: v });

  it('by is the name of the contributor of the current code, absent for the base archive', () => {
    const out = buildCodes(base, [added('PF_Trial', '2002', 'A1', OTHER, 'Veli'), added('RES_MT01', '1001', 'zzz', THIRD, 'Can')], [], ME);
    expect(out.entries).toEqual([
      { trial: 'RES_MT01', seed: '1001', code: '714', up: 0, down: 0 },
      { trial: 'PF_Trial', seed: '2002', code: 'A1', by: { name: 'Veli' }, up: 0, down: 0 },
    ]);
  });

  it('by is a card: the in-game name, else the Discord name; icon, prestige and level only when known', () => {
    const rich: AddedRow = { ...added('PF_Trial', '2002', 'A1', OTHER, 'Veli'), game_name: 'Veli 620km/h', game_icon: 38, game_prestige: 12, game_level: 45 };
    const out = buildCodes([], [rich, added('PF_Trial', '3003', 'B2', OTHER, 'Veli')], [], ME);
    expect((out.entries[0] as CodesEntry).by).toEqual({ name: 'Veli 620km/h', icon: 38, prestige: 12, level: 45 });
    expect(Object.keys((out.entries[0] as CodesEntry).by!)).toEqual(['name', 'icon', 'prestige', 'level']);
    expect((out.entries[1] as CodesEntry).by).toEqual((out.entries[0] as CodesEntry).by);
    expect(out.contributors).toEqual([{ name: 'Veli 620km/h', count: 2, icon: 38, prestige: 12, level: 45 }]);
    expect(Object.keys(out.contributors[0])).toEqual(['name', 'count', 'icon', 'prestige', 'level']);
  });

  it('cards: cleaned names, numbers only when whole and in range, a missing users row', () => {
    expect(cardOf({ name: 'Ben', game_name: null, game_icon: null, game_prestige: null, game_level: null })).toEqual({ name: 'Ben' });
    expect(cardOf({ name: 'Ben', game_name: '\u200b\u202e', game_icon: 0, game_prestige: 0, game_level: 0 })).toEqual({ name: 'Ben', icon: 0, prestige: 0, level: 0 });
    expect(cardOf({ name: 'Ben', game_name: 'x'.repeat(40) }).name).toBe('x'.repeat(32));
    expect(cardOf({ name: null })).toEqual({ name: 'bilinmeyen' });
    expect(cardOf({})).toEqual({ name: 'bilinmeyen' });
    expect(cardOf({ name: 'Ben', game_icon: 100, game_prestige: 1000, game_level: -1 })).toEqual({ name: 'Ben' });
    expect(cardOf({ name: 'Ben', game_icon: 1.5, game_prestige: Number.NaN, game_level: '7' })).toEqual({ name: 'Ben', level: 7 });
    expect(cardOf({ name: 'Ben', game_icon: '38x', game_prestige: '', game_level: ' 7' })).toEqual({ name: 'Ben' });
  });

  it('keeps trial, seed, code first in every entry', () => {
    const out = buildCodes(base, [added('PF_Trial', '2002', 'A1', OTHER, 'Veli')], [vote(ME, 'PF_Trial', '2002', 'A1', 1)], ME);
    expect(Object.keys(out.entries[0])).toEqual(['trial', 'seed', 'code', 'up', 'down']);
    expect(Object.keys(out.entries[1])).toEqual(['trial', 'seed', 'code', 'by', 'up', 'down', 'mine']);
  });

  it('up, down and mine; votes on another code do not count', () => {
    const votes = [
      vote(ME, 'RES_MT01', '1001', '714', -1),
      vote(OTHER, 'RES_MT01', '1001', '714', 1),
      vote(THIRD, 'res_mt01', '1001', '714', 1),
      vote('423456789012345678', 'RES_MT01', '1001', 'old', 1),
    ];
    const mine = buildCodes(base, [], votes, ME).entries[0];
    expect(mine).toEqual({ trial: 'RES_MT01', seed: '1001', code: '714', up: 2, down: 1, mine: 'down' });
    const theirs = buildCodes(base, [], votes, OTHER).entries[0] as CodesEntry;
    expect(theirs.mine).toBe('up');
    const nobody = buildCodes(base, [], votes, '523456789012345678').entries[0];
    expect('mine' in nobody).toBe(false);
  });

  it('a vote on the same code in other case counts; the last row of a voter wins', () => {
    const t = tally(base, [vote(ME, 'RES_MT01', '1001', '714', 1), vote(ME, 'res_mt01', '1001', '714', -1)], ME);
    expect(t.get('res_mt01|1001')).toEqual({ up: 0, down: 1, mine: 'down' });
    const c = tally([{ trial: 'X_Y', seed: '1001', code: 'abc' }], [vote(ME, 'X_Y', '1001', 'ABC', 1)], ME);
    expect(c.get('x_y|1001')).toEqual({ up: 1, down: 0, mine: 'up' });
  });

  it('contributors: everyone with an added code, most first, ties by name', () => {
    const rows: AddedRow[] = [];
    const person = (id: string, name: string, n: number) => {
      for (let i = 0; i < n; i++) rows.push(added('PF_Trial', String(1001 * (rows.length + 1)), 'c', id, name));
    };
    person('10001', 'Zed', 5);
    person('10002', 'ali', 3);
    person('10003', 'Bora', 3);
    person('10004', 'Ali', 3);
    for (let i = 0; i < 8; i++) person(String(20000 + i), `P${i}`, 1);
    const out = buildCodes([], rows, [], ME);
    expect(out.contributors).toHaveLength(12);
    expect(out.contributors.slice(0, 6)).toEqual([
      { name: 'Zed', count: 5 },
      { name: 'Ali', count: 3 },
      { name: 'ali', count: 3 },
      { name: 'Bora', count: 3 },
      { name: 'P0', count: 1 },
      { name: 'P1', count: 1 },
    ]);
    expect(out.contributors.at(-1)).toEqual({ name: 'P7', count: 1 });
  });

  it('contributors: at most 500; ties by the shown (in-game) name', () => {
    const many: AddedRow[] = Array.from({ length: 620 }, (_, i) => added('PF_Trial', String(1001 * (i + 1)), 'c', String(100000 + i), `N${String(i).padStart(3, '0')}`));
    many.push(added('PF_Trial', '9', 'c', '100000', 'N000'));
    const list = contributorsOf(many);
    expect(list).toHaveLength(500);
    expect(list[0]).toEqual({ name: 'N000', count: 2 });
    expect(list.at(-1)).toEqual({ name: 'N499', count: 1 });
    const named = contributorsOf([
      { ...added('A', '1', 'c', '10001', 'Zed'), game_name: 'Able' },
      added('A', '2', 'c', '10002', 'Bob'),
    ]);
    expect(named.map((c) => c.name)).toEqual(['Able', 'Bob']);
  });

  it('the answer has no owner; the version hashes entries and contributors only', () => {
    const owner: OwnerPerson = { discord_id: OWNER, name: 'Kadrxy', game_name: 'Kadrxy 620km/h', game_icon: 38, game_prestige: 12, game_level: 45 };
    const none = buildCodes(base, [], [], ME);
    const out = buildCodes(base, [], [], ME, owner);
    expect(Object.keys(none)).toEqual(['version', 'entries', 'contributors']);
    expect(Object.keys(out)).toEqual(['version', 'entries', 'contributors']);
    expect(out.version).toBe(codesVersion({ entries: out.entries, contributors: out.contributors }));
  });

  it('the owner row credits the archive: by is the owner card, own for the owner', () => {
    const owner: OwnerPerson = { discord_id: OWNER, name: 'Kadrxy', game_name: 'Kadrxy 620km/h', game_icon: 38, game_prestige: 12, game_level: 45 };
    const card = { name: 'Kadrxy 620km/h', icon: 38, prestige: 12, level: 45 };
    expect((buildCodes(base, [], [], ME, owner).entries[0] as CodesEntry).by).toEqual(card);
    expect('own' in buildCodes(base, [], [], OWNER, owner).entries[0]).toBe(true);
    expect('by' in buildCodes(base, [], [], ME).entries[0]).toBe(false);
    expect(buildCodes(base, [], [], ME, { ...owner, game_level: 46 }).version).not.toBe(buildCodes(base, [], [], ME, owner).version);
  });

  it('the base archive belongs to the owner: by, own for the owner and the contributors count, when the owner has a users row', () => {
    const owner = { discord_id: OWNER, name: 'Kadrxy', game_name: 'Kadrxy 620km/h', game_icon: 38, game_prestige: 12, game_level: 45 };
    const card = { name: 'Kadrxy 620km/h', icon: 38, prestige: 12, level: 45 };
    const twoBase = [...base, { trial: 'PF_Trial', seed: '2002', code: 'B1' }];
    const rows = [added('PF_Trial', '3003', 'C1', OTHER, 'Veli'), added('PF_Trial', '4004', 'D1', OWNER, 'Kadrxy')];
    const out = buildCodes(twoBase, rows, [], ME, owner);
    expect((out.entries as CodesEntry[]).map((e) => e.by)).toEqual([card, card, { name: 'Veli' }, card]);
    expect(out.entries.every((e) => !('own' in e))).toBe(true);
    expect(out.contributors).toEqual([{ name: 'Kadrxy 620km/h', count: 3, icon: 38, prestige: 12, level: 45 }, { name: 'Veli', count: 1 }]);
    const mine = buildCodes(twoBase, rows, [], OWNER, owner);
    expect(mine.entries.map((e) => 'own' in e)).toEqual([true, true, false, true]);
    expect(Object.keys(mine.entries[0])).toEqual(['trial', 'seed', 'code', 'by', 'up', 'down', 'own']);
    expect(mine.version).not.toBe(out.version);
    // A confirmation of an archive code by the owner counts once.
    const confirmed = [...rows, { ...added('RES_MT01', '1001', '714', OWNER, 'Kadrxy') }];
    expect(buildCodes(twoBase, rows, [], ME, owner, confirmed).contributors[0].count).toBe(3);
    // Without the owner's id (no users row) the archive stays unattributed.
    const { discord_id: _id, ...noId } = owner;
    expect('by' in buildCodes(twoBase, [], [], ME, noId).entries[0]).toBe(false);
  });

  it('an archive entry with a by id belongs to that person: their card, own for them, their count; the rest stays with the owner', () => {
    const owner = { discord_id: OWNER, name: 'Kadrxy' };
    const veli = { discord_id: OTHER, name: 'Veli', game_name: 'Veli 620km/h', game_icon: 7, game_prestige: 0, game_level: 3 };
    const veliCard = { name: 'Veli 620km/h', icon: 7, prestige: 0, level: 3 };
    const twoBase = [...base, { trial: 'PF_Trial', seed: '2002', code: 'B1', by: OTHER }];
    const out = buildCodes(twoBase, [], [], ME, owner, [], [veli]);
    expect((out.entries as CodesEntry[]).map((e) => e.by)).toEqual([{ name: 'Kadrxy' }, veliCard]);
    expect(out.contributors).toEqual([{ name: 'Kadrxy', count: 1 }, { ...veliCard, count: 1 }]);
    expect(out.entries.every((e) => !('own' in e))).toBe(true);
    expect(buildCodes(twoBase, [], [], OTHER, owner, [], [veli]).entries.map((e) => 'own' in e)).toEqual([false, true]);
    // A vote of the credited person on their own entry does not count.
    expect(buildCodes(twoBase, [], [vote(OTHER, 'PF_Trial', '2002', 'B1', 1)], ME, owner, [], [veli]).entries[1]).toMatchObject({ up: 0, down: 0 });
    // Their confirmation of their own archive code counts once.
    const confirmed = [added('PF_Trial', '2002', 'B1', OTHER, 'Veli')];
    expect(buildCodes(twoBase, [], [], ME, owner, confirmed, [veli]).contributors).toEqual(out.contributors);
    // Without the owner the credited entry keeps its person; a by id with no person given shows as unknown.
    const noOwner = buildCodes(twoBase, [], [], ME, null, [], [veli]);
    expect((noOwner.entries as CodesEntry[]).map((e) => e.by)).toEqual([undefined, veliCard]);
    expect(noOwner.contributors).toEqual([{ ...veliCard, count: 1 }]);
    expect((buildCodes(twoBase, [], [], ME, null, [], []).entries[1] as CodesEntry).by).toEqual({ name: 'bilinmeyen' });
  });

  it('counts every added contribution, also ones the base archive hides', () => {
    const out = buildCodes(base, [added('RES_MT01', '1001', 'zzz', OTHER, 'Veli')], [], ME);
    expect(out.contributors).toEqual([{ name: 'Veli', count: 1 }]);
  });

  it('version hashes everything the caller receives', () => {
    const a = buildCodes(base, [], [], ME);
    expect(a.version).toBe(codesVersion({ entries: a.entries, contributors: a.contributors }));
    expect(a.version).toMatch(/^[0-9a-f]{12}$/);
    const voted = buildCodes(base, [], [vote(OTHER, 'RES_MT01', '1001', '714', 1)], ME);
    expect(voted.version).not.toBe(a.version);
    const mine = buildCodes(base, [], [vote(OTHER, 'RES_MT01', '1001', '714', 1)], OTHER);
    expect(mine.version).not.toBe(voted.version);
  });
});

// ------------------------------------------------------------------------------------------ handlers

// A base-archive key (data/community.json) and a key that is not in it.
const BASE = { trial: 'RES_MT01', seed: '665665', code: '714' };
const FREE = { trial: 'PF_Trial', seed: '999999' };

interface Db {
  contributions: { discord_id: string; trial: string; seed: string; code: string; status: string }[];
  users: Map<string, string>;
  /** The Outlast preview columns per user (absent: all null). */
  games: Map<string, Person>;
  votes: { discord_id: string; trial: string; seed: string; code: string; vote: number; at: number }[];
  posts: Set<string>;
  meta: Map<string, string>;
  metaWrites: number;
  metaDown?: boolean;
}
let db: Db;
let clock = 0;

/** A users row as the LEFT JOIN gives it (all null for a contributor with no users row). */
const userRow = (id: string) => ({
  name: db.users.get(id) ?? null,
  game_name: null,
  game_icon: null,
  game_prestige: null,
  game_level: null,
  ...db.games.get(id),
});

function install() {
  const fake = fakeSql((text, v) => {
    if (text.startsWith('SELECT count(*)::int AS n FROM contributions')) return [{ n: 0 }];
    if (text.startsWith('SELECT c.trial, c.seed, c.code, c.discord_id, ') && text.includes('FROM contributions c')) {
      const wanted = text.includes("status IN ('added', 'same')") ? ['added', 'same'] : ['added'];
      return db.contributions.filter((c) => wanted.includes(c.status)).map((c) => ({ ...c, ...userRow(c.discord_id) }));
    }

    if (text.startsWith('SELECT discord_id, name, game_name, game_icon, game_prestige, game_level FROM users WHERE discord_id = ANY($::text[])')) {
      return (v[0] as string[]).filter((id) => db.users.has(id)).map((id) => ({ discord_id: id, ...userRow(id) }));
    }
    if (text.startsWith('SELECT name, game_name, game_icon, game_prestige, game_level FROM users WHERE discord_id = $')) {
      return db.users.has(v[0] as string) ? [userRow(v[0] as string)] : [];
    }
    if (text.startsWith('SELECT value FROM meta WHERE key = $')) {
      return db.meta.has(v[0] as string) ? [{ value: db.meta.get(v[0] as string) }] : [];
    }
    if (text.startsWith('INSERT INTO meta (key, value) VALUES ($, $) ON CONFLICT (key) DO UPDATE SET value = EXCLUDED.value')) {
      if (db.metaDown) throw new Error('meta write failed');
      db.metaWrites++;
      db.meta.set(v[0] as string, v[1] as string);
      return [];
    }
    if (text.startsWith('INSERT INTO contributions') && text.includes("SELECT $, $, '', $, 'same' WHERE NOT EXISTS")) {
      const [discord_id, trial, code] = v as string[];
      const have = db.contributions.some((c) => c.discord_id === discord_id && c.trial.toLowerCase() === trial.toLowerCase() && c.seed === '' && c.code.toLowerCase() === code.toLowerCase() && (c.status === 'added' || c.status === 'same'));
      if (!have) db.contributions.push({ discord_id, trial, seed: '', code, status: 'same' });
      return [];
    }
    if (text.startsWith('DELETE FROM contributions WHERE discord_id = $') && text.includes("seed = '' AND lower(code) = lower($)")) {
      const [who, trial, code] = v as string[];
      const gone = db.contributions.filter((c) => c.discord_id === who && c.trial.toLowerCase() === trial.toLowerCase() && c.seed === '' && c.code.toLowerCase() === code.toLowerCase());
      db.contributions = db.contributions.filter((c) => !gone.includes(c));
      return gone.map((c) => ({ status: c.status }));
    }
    if (text.startsWith('INSERT INTO contributions') && text.includes("SELECT $, $, $, $, 'same' WHERE NOT EXISTS")) {
      const [discord_id, trial, seed, code] = v as string[];
      const have = db.contributions.some((c) => c.discord_id === discord_id && c.trial.toLowerCase() === trial.toLowerCase() && c.seed === seed && (c.status === 'added' || c.status === 'same'));
      if (!have) db.contributions.push({ discord_id, trial, seed, code, status: 'same' });
      return [];
    }
    if (text.startsWith('DELETE FROM contributions WHERE discord_id = $')) {
      const [who, trial, seed] = v as string[];
      const gone = db.contributions.filter((c) => c.discord_id === who && (trial === undefined || (c.trial.toLowerCase() === trial.toLowerCase() && c.seed === seed)));
      db.contributions = db.contributions.filter((c) => !gone.includes(c));
      return gone.map((c) => ({ status: c.status }));
    }
    if (text.startsWith('INSERT INTO contributions')) {
      const [discord_id, trial, seed, code, status] = v as string[];
      db.contributions.push({ discord_id, trial, seed, code, status });
      return [];
    }
    if (text.startsWith('SELECT discord_id, trial, seed, code, vote FROM votes WHERE seed = $')) {
      return db.votes.filter((r) => r.seed === v[0]).sort((a, b) => a.at - b.at);
    }
    if (text.startsWith('SELECT discord_id, trial, seed, code, vote FROM votes ORDER BY')) return [...db.votes].sort((a, b) => a.at - b.at);
    if (text.startsWith('INSERT INTO votes')) {
      const [voter, trial, seed, code, vote] = v as [string, string, string, string, number];
      const i = db.votes.findIndex((r) => r.discord_id === voter && r.trial === trial && r.seed === seed);
      const row = { discord_id: voter, trial, seed, code, vote, at: ++clock };
      if (i >= 0) db.votes[i] = row;
      else db.votes.push(row);
      return [];
    }
    if (text.startsWith('DELETE FROM votes')) {
      const [voter, trial, seed] = v as string[];
      db.votes = db.votes.filter((r) => !(r.discord_id === voter && r.trial === trial && r.seed === seed));
      return [];
    }
    if (text.startsWith('INSERT INTO vote_posts')) {
      const key = (v as string[]).join('|');
      if (db.posts.has(key)) return [];
      db.posts.add(key);
      return [{ first: 1 }];
    }
    throw new Error(`unexpected SQL: ${text}`);
  });
  vi.mocked(sql).mockReturnValue(fake.q);
  return fake;
}

const as = (id: string) => vi.mocked(authenticate).mockResolvedValue({ ok: true, user: { id, name: 'n', allowed: true } });
const send = async (body: unknown) => {
  const res = await contributePOST(new Request('https://x.test/api/contribute', { method: 'POST', body: JSON.stringify(body) }));
  return { status: res.status, body: (await res.json()) as Record<string, unknown> };
};
const codes = async () => (await (await codesGET(new Request('https://x.test/api/codes'))).json()) as CodesAnswer;
const entryOf = (a: CodesAnswer, trial: string, seed: string) => a.entries.find((e) => e.trial === trial && e.seed === seed)! as CodesEntry;
const seedlessOf = (a: CodesAnswer, trial: string) => a.entries.filter((x) => x.trial === trial && x.seed === '');

beforeEach(() => {
  db = { contributions: [], users: new Map([[ME, 'Ben'], [OTHER, 'Veli']]), games: new Map(), votes: [], posts: new Set(), meta: new Map(), metaWrites: 0 };
  install();
  as(ME);
  vi.mocked(post).mockClear();
  // The owner is known but has no users row unless a test adds one.
  vi.mocked(ownerId).mockReset();
  vi.mocked(ownerId).mockResolvedValue(OWNER);
  // This instance has not looked the owner up yet.
  vi.mocked(knownOwner).mockReset();
  vi.mocked(knownOwner).mockReturnValue(null);
});

describe('POST /api/contribute votes', () => {
  it('up, then none', async () => {
    expect(await send({ ...BASE, vote: 'up' })).toEqual({ status: 200, body: { status: 'voted', up: 1, down: 0 } });
    expect(db.votes).toMatchObject([{ discord_id: ME, trial: 'RES_MT01', seed: '665665', code: '714', vote: 1 }]);
    expect(await send({ ...BASE, vote: 'none' })).toEqual({ status: 200, body: { status: 'voted', up: 0, down: 0 } });
    expect(db.votes).toEqual([]);
    expect(post).not.toHaveBeenCalled();
    expect(db.contributions).toEqual([]);
  });

  it('down posts to #contributor once per person and code: down, none, down, up, down and a double down post once', async () => {
    as(OTHER);
    await send({ ...BASE, vote: 'up' });
    as(ME);
    expect(await send({ ...BASE, vote: 'down' })).toEqual({ status: 200, body: { status: 'voted', up: 1, down: 1 } });
    expect(post).toHaveBeenCalledTimes(1);
    expect(post).toHaveBeenCalledWith('DISCORD_CONTRIB_CHANNEL_ID', msgVotedWrong(ME, 'RES_MT01', '665665', '714', 1, 1));
    expect(msgVotedWrong(ME, 'RES_MT01', '665665', '714', 1, 1)).toBe(`<@${ME}> marked Solve The Murder #665 -> \`714\` as wrong (up 1, down 1)`);
    await send({ ...BASE, vote: 'none' });
    await send({ ...BASE, vote: 'down' });
    await send({ ...BASE, vote: 'up' });
    await send({ ...BASE, vote: 'down' });
    await Promise.all([send({ ...BASE, vote: 'down' }), send({ ...BASE, vote: 'down' })]);
    expect(post).toHaveBeenCalledTimes(1);
    expect([...db.posts]).toEqual([`${ME}|RES_MT01|665665|714`]);
    // Another person marking the same code posts their own line.
    as(OTHER);
    await send({ ...BASE, vote: 'down' });
    expect(post).toHaveBeenCalledTimes(2);
  });

  it('a trial id in other case votes on the stored entry', async () => {
    await send({ ...BASE, trial: 'res_mt01', vote: 'up' });
    expect(db.votes[0].trial).toBe('RES_MT01');
  });

  it('stale code: 409; no code for the key: 404; nothing stored', async () => {
    expect(await send({ ...BASE, code: '715', vote: 'up' })).toEqual({ status: 409, body: { ok: false, reason: 'stale' } });
    expect(await send({ ...FREE, code: '1', vote: 'up' })).toEqual({ status: 404, body: { ok: false, reason: 'none' } });
    expect(db.votes).toEqual([]);
  });

  it('a vote other than up/down/none, or an invalid entry, is 400', async () => {
    for (const vote of ['yes', 'UP', '', null, 1, true, {}]) {
      expect((await send({ ...BASE, vote })).status, String(vote)).toBe(400);
    }
    expect((await send({ ...BASE, seed: '665666', vote: 'up' })).status).toBe(400);
    expect((await send({ ...BASE, code: ' 714', vote: 'up' })).status).toBe(400);
    expect((await send({ trial: 'RES_MT01', seed: '665665', vote: 'up' })).status).toBe(400);
    expect(db.votes).toEqual([]);
  });

  it('only votes on the current code count', async () => {
    db.votes.push({ discord_id: OTHER, trial: 'RES_MT01', seed: '665665', code: 'older', vote: -1, at: ++clock });
    expect((await send({ ...BASE, vote: 'up' })).body).toEqual({ status: 'voted', up: 1, down: 0 });
  });

  it('a same contribution records an up vote by the sender', async () => {
    expect(await send({ ...BASE, code: '714' })).toEqual({ status: 200, body: { status: 'same' } });
    expect(db.votes).toMatchObject([{ discord_id: ME, trial: 'RES_MT01', seed: '665665', code: '714', vote: 1 }]);
    expect(db.contributions).toMatchObject([{ discord_id: ME, trial: 'RES_MT01', seed: '665665', code: '714', status: 'same' }]);
    expect(post).not.toHaveBeenCalled();
    // It replaces an earlier down vote.
    await send({ ...BASE, vote: 'down' });
    await send({ ...BASE });
    expect(db.votes).toHaveLength(1);
    expect(db.votes[0].vote).toBe(1);
    // A repeat adds no second row.
    expect(db.contributions).toHaveLength(1);
  });

  it('a same save counts for the contributors list: only-same people appear, keys count once', async () => {
    await send({ ...BASE });
    await send({ ...BASE });
    expect((await codes()).contributors).toEqual([CREDITED_ROW, { name: 'Ben', count: 1 }]);
    const before = (await codes()).version;
    as(OTHER);
    await send({ ...BASE });
    const out = await codes();
    expect(out.contributors).toEqual([CREDITED_ROW, { name: 'Ben', count: 1 }, { name: 'Veli', count: 1 }]);
    expect(out.version).not.toBe(before);
    expect(db.contributions.map((c) => c.status)).toEqual(['same', 'same']);
  });

  it('an added and a same row on one key count 1, on two keys 2; by and own come from the added row only', async () => {
    await send({ ...FREE, code: 'A1' });
    await send({ ...FREE, code: 'A1' }); // same by the contributor: no extra row
    expect(db.contributions.map((c) => c.status)).toEqual(['added']);
    await send({ ...BASE });
    expect(db.contributions.map((c) => c.status)).toEqual(['added', 'same']);
    const mine = await codes();
    expect(mine.contributors).toEqual([CREDITED_ROW, { name: 'Ben', count: 2 }]);
    expect(entryOf(mine, 'PF_Trial', '999999')).toMatchObject({ by: { name: 'Ben' }, own: true });
    expect('by' in entryOf(mine, 'RES_MT01', '665665')).toBe(false);
    expect('own' in entryOf(mine, 'RES_MT01', '665665')).toBe(false);
    expect(post).toHaveBeenCalledTimes(1);
  });

  it('contributorsOf counts distinct keys over added and same rows', () => {
    const r = (discord_id: string, trial: string, seed: string): AddedRow => ({ trial, seed, code: 'x', discord_id, name: discord_id === ME ? 'Ben' : 'Veli' });
    expect(contributorsOf([r(ME, 'PF_Trial', '1'), r(ME, 'pf_trial', '1'), r(ME, 'PF_Trial', '2'), r(OTHER, 'PF_Trial', '1')])).toEqual([
      { name: 'Ben', count: 2 },
      { name: 'Veli', count: 1 },
    ]);
  });

  const mineRow = (trial: string, seed: string, code: string): AddedRow => ({ trial, seed, code, discord_id: ME, name: 'Ben' });

  it('contributorsOf counts a code once when the seedless row came first', () => {
    expect(contributorsOf([mineRow('PF_Trial', '', 'ab12'), mineRow('pf_trial', '7', 'AB12')])).toEqual([{ name: 'Ben', count: 1 }]);
  });

  it('contributorsOf counts a code once when the seeded row came first', () => {
    expect(contributorsOf([mineRow('PF_Trial', '7', 'AB12'), mineRow('pf_trial', '', 'ab12')])).toEqual([{ name: 'Ben', count: 1 }]);
  });

  it('contributorsOf still counts two different codes twice', () => {
    expect(contributorsOf([mineRow('PF_Trial', '', 'AB12'), mineRow('PF_Trial', '7', 'CD34')])).toEqual([{ name: 'Ben', count: 2 }]);
  });

  it('a vote on the sender own added code is 404 none and stores nothing; another player code still takes votes', async () => {
    await send({ ...FREE, code: 'A1' });
    expect(await send({ ...FREE, code: 'A1', vote: 'up' })).toEqual({ status: 404, body: { ok: false, reason: 'none' } });
    expect(await send({ ...FREE, code: 'A1', vote: 'down' })).toEqual({ status: 404, body: { ok: false, reason: 'none' } });
    expect(db.votes).toEqual([]);
    expect(post).toHaveBeenCalledTimes(1);
    as(OTHER);
    expect(await send({ ...FREE, code: 'A1', vote: 'up' })).toEqual({ status: 200, body: { status: 'voted', up: 1, down: 0 } });
  });

  it('saving the same code: no up vote by its contributor, an up vote by another player', async () => {
    await send({ ...FREE, code: 'A1' });
    expect(await send({ ...FREE, code: 'a1' })).toEqual({ status: 200, body: { status: 'same' } });
    expect(db.votes).toEqual([]);
    as(OTHER);
    expect(await send({ ...FREE, code: 'A1' })).toEqual({ status: 200, body: { status: 'same' } });
    expect(db.votes).toMatchObject([{ discord_id: OTHER, vote: 1 }]);
  });

  it('added and conflict still work and post as before', async () => {
    expect((await send({ ...FREE, code: 'A1' })).body).toEqual({ status: 'added' });
    as(OTHER);
    expect((await send({ ...FREE, code: 'B2' })).body).toEqual({ status: 'conflict' });
    expect(db.contributions.map((c) => c.status)).toEqual(['added', 'conflict']);
    expect(post).toHaveBeenCalledTimes(2);
  });
});

describe('GET /api/codes', () => {
  it('by, up, down, mine and contributors', async () => {
    await send({ ...FREE, code: 'A1' });
    as(OTHER);
    await send({ ...FREE, code: 'A1', vote: 'down' });
    await send({ ...BASE, vote: 'up' });
    as(ME);
    const mine = await codes();
    expect(Object.keys(mine)).toEqual(['version', 'entries', 'contributors']);
    expect(entryOf(mine, 'PF_Trial', '999999')).toEqual({ trial: 'PF_Trial', seed: '999999', code: 'A1', by: { name: 'Ben' }, up: 0, down: 1, own: true });
    expect(entryOf(mine, 'RES_MT01', '665665')).toEqual({ trial: 'RES_MT01', seed: '665665', code: '714', up: 1, down: 0 });
    expect(mine.contributors).toEqual([CREDITED_ROW, { name: 'Ben', count: 1 }]);
    as(OTHER);
    const theirs = await codes();
    expect(entryOf(theirs, 'PF_Trial', '999999').mine).toBe('down');
    expect(entryOf(theirs, 'RES_MT01', '665665').mine).toBe('up');
    expect(theirs.version).not.toBe(mine.version);
  });

  it('own: true only on the caller own added entry, and the version follows it', async () => {
    await send({ ...FREE, code: 'A1' });
    as(OTHER);
    await send({ trial: 'PF_Trial', seed: '888888', code: 'B2' });
    const theirs = await codes();
    expect(entryOf(theirs, 'PF_Trial', '888888')).toMatchObject({ own: true });
    expect('own' in entryOf(theirs, 'PF_Trial', '999999')).toBe(false);
    expect('own' in entryOf(theirs, 'RES_MT01', '665665')).toBe(false);
    as(ME);
    const mine = await codes();
    expect(Object.keys(entryOf(mine, 'PF_Trial', '999999'))).toEqual(['trial', 'seed', 'code', 'by', 'up', 'down', 'own']);
    expect('own' in entryOf(mine, 'PF_Trial', '888888')).toBe(false);
    expect(mine.version).not.toBe(theirs.version);
  });

  it('with the owner signed in, the archive belongs to the owner: by, own, no votes or implicit vote from the owner', async () => {
    db.users.set(OWNER, 'Kadrxy');
    const theirs = await codes();
    expect(entryOf(theirs, 'RES_MT01', '665665').by).toEqual({ name: 'Kadrxy' });
    expect('own' in entryOf(theirs, 'RES_MT01', '665665')).toBe(false);
    expect(theirs.contributors[0]).toEqual({ name: 'Kadrxy', count: OWNED });
    expect((await send({ ...BASE, vote: 'up' })).body).toEqual({ status: 'voted', up: 1, down: 0 });

    as(OWNER);
    const mine = await codes();
    expect(entryOf(mine, 'RES_MT01', '665665').own).toBe(true);
    expect(await send({ ...BASE, vote: 'down' })).toEqual({ status: 404, body: { ok: false, reason: 'none' } });
    expect(await send(BASE)).toEqual({ status: 200, body: { status: 'same' } });
    expect(db.votes.filter((v) => v.discord_id === OWNER)).toEqual([]);
    expect((await codes()).contributors[0]).toEqual({ name: 'Kadrxy', count: OWNED });
  });

  it('archive entries credited to someone show their card, else the name the archive gives them; own for them', async () => {
    const [id] = creditedIds(pickBaseEntries(archive));
    const name = pickCredits(archive).get(id)!;
    const theirs = pickBaseEntries(archive).find((x) => x.by === id)!;
    const key = { trial: theirs.trial, seed: theirs.seed, code: theirs.code };
    db.users.set(OWNER, 'Kadrxy');
    const before = await codes();
    expect(entryOf(before, key.trial, key.seed).by).toEqual({ name });
    expect(entryOf(before, 'RES_MT01', '665665').by).toEqual({ name: 'Kadrxy' });
    expect(before.contributors).toEqual([{ name: 'Kadrxy', count: OWNED }, CREDITED_ROW]);
    db.users.set(id, 'Discord adı');
    expect(entryOf(await codes(), key.trial, key.seed).by).toEqual({ name: 'Discord adı' });
    expect((await send({ ...key, vote: 'up' })).body).toEqual({ status: 'voted', up: 1, down: 0 });

    as(id);
    const mine = await codes();
    expect(entryOf(mine, key.trial, key.seed).own).toBe(true);
    expect('own' in entryOf(mine, 'RES_MT01', '665665')).toBe(false);
    expect(await send({ ...key, vote: 'down' })).toEqual({ status: 404, body: { ok: false, reason: 'none' } });
    expect(await send(key)).toEqual({ status: 200, body: { status: 'same' } });
    expect((await codes()).contributors).toEqual([{ name: 'Kadrxy', count: OWNED }, { name: 'Discord adı', count: CREDITED }]);
  });

  it('a vote the contributor cast on their own entry before it was theirs does not count', async () => {
    db.votes.push({ discord_id: OWNER, trial: 'RES_MT01', seed: '665665', code: '714', vote: 1, at: ++clock });
    expect(entryOf(await codes(), 'RES_MT01', '665665')).toMatchObject({ up: 1, down: 0 });
    db.users.set(OWNER, 'Kadrxy');
    expect(entryOf(await codes(), 'RES_MT01', '665665')).toMatchObject({ up: 0, down: 0 });
    expect((await send({ ...BASE, vote: 'up' })).body).toEqual({ status: 'voted', up: 1, down: 0 });
    as(OWNER);
    expect('mine' in entryOf(await codes(), 'RES_MT01', '665665')).toBe(false);
  });

  it('own comes after mine in the entry (pure builder)', () => {
    const rows: AddedRow[] = [{ trial: 'PF_Trial', seed: '2002', code: 'A1', discord_id: ME, name: 'Ben' }];
    const out = buildCodes([], rows, [], ME);
    expect(Object.keys(out.entries[0])).toEqual(['trial', 'seed', 'code', 'by', 'up', 'down', 'own']);
    expect(out.version).toBe(codesVersion({ entries: out.entries, contributors: out.contributors }));
    expect('own' in buildCodes([], rows, [], OTHER).entries[0]).toBe(false);
  });

  // The first archive code nobody is credited for: the owner's, so its `by` is the owner card.
  const OWNED_CODE = pickBaseEntries(archive).find((e) => e.by === undefined && e.seed !== '')!;
  const archiveBy = (a: CodesAnswer) => entryOf(a, OWNED_CODE.trial, OWNED_CODE.seed).by;

  it('the owner row credits the archive; /api/codes has no owner and the version matches the session', async () => {
    const plain = await codes();
    expect(Object.keys(plain)).toEqual(['version', 'entries', 'contributors']);
    expect(archiveBy(plain)).toBeUndefined();

    db.users.set(OWNER, 'Kadrxy');
    const withOwner = await codes();
    expect(Object.keys(withOwner)).toEqual(['version', 'entries', 'contributors']);
    expect(archiveBy(withOwner)).toEqual({ name: 'Kadrxy' });
    expect(withOwner.version).not.toBe(plain.version);
    db.games.set(OWNER, { game_name: 'Kadrxy 620km/h', game_icon: 38, game_prestige: 12, game_level: 45 });
    const session = (await (await sessionGET(new Request('https://x.test/api/session'))).json()) as { codesVersion: string };
    const later = await codes();
    expect(archiveBy(later)).toEqual({ name: 'Kadrxy 620km/h', icon: 38, prestige: 12, level: 45 });
    expect(session.codesVersion).toBe(later.version);
  });

  it('no archive credit when the owner lookup fails or hangs', async () => {
    db.users.set(OWNER, 'Kadrxy');
    vi.mocked(ownerId).mockResolvedValue(null);
    expect(archiveBy(await codes())).toBeUndefined();
    vi.mocked(ownerId).mockRejectedValue(new Error('discord down'));
    expect(archiveBy(await codes())).toBeUndefined();
    vi.useFakeTimers();
    try {
      vi.mocked(ownerId).mockReturnValue(new Promise(() => {}));
      const pending = codes();
      await vi.advanceTimersByTimeAsync(2000);
      expect(archiveBy(await pending)).toBeUndefined();
    } finally {
      vi.useRealTimers();
    }
  });

  // Each test below uses its own owner id: the store writes meta once per instance and owner.
  it('the owner id is kept in meta, so the archive credit and the version stay while Discord is slow or down', async () => {
    const BOSS = '888888888888888888';
    db.users.set(BOSS, 'Boss');
    vi.mocked(ownerId).mockResolvedValue(BOSS);
    const first = await codes();
    expect(archiveBy(first)).toEqual({ name: 'Boss' });
    expect(db.meta.get('owner_id')).toBe(BOSS);

    // A cold instance while Discord hangs: the kept id answers at once, and the lookup only warms up in the background.
    vi.mocked(ownerId).mockReset();
    vi.mocked(ownerId).mockReturnValue(new Promise(() => {}));
    const t = performance.now();
    const down = await codes();
    expect(performance.now() - t).toBeLessThan(1000);
    expect(archiveBy(down)).toEqual({ name: 'Boss' });
    expect(down.version).toBe(first.version);
    expect(ownerId).toHaveBeenCalledTimes(1);
    vi.mocked(ownerId).mockResolvedValue(null);
    expect((await codes()).version).toBe(first.version);
    const session = (await (await sessionGET(new Request('https://x.test/api/session'))).json()) as { codesVersion: string };
    expect(session.codesVersion).toBe(first.version);
  });

  it("this instance's own lookup wins over a different kept id and replaces it, once", async () => {
    const OLD = '777777777777777777';
    const NEW = '666666666666666666';
    db.users.set(OLD, 'Old');
    db.users.set(NEW, 'New');
    db.meta.set('owner_id', OLD);
    vi.mocked(knownOwner).mockReturnValue(NEW);
    expect(archiveBy(await codes())).toEqual({ name: 'New' });
    expect(db.meta.get('owner_id')).toBe(NEW);
    await codes();
    expect(db.metaWrites).toBe(1);
    expect(ownerId).not.toHaveBeenCalled();
  });

  it('a failed meta write still answers with the archive credit, and is tried again', async () => {
    const SOLO = '444444444444444444';
    db.users.set(SOLO, 'Solo');
    vi.mocked(knownOwner).mockReturnValue(SOLO);
    db.metaDown = true;
    expect(archiveBy(await codes())).toEqual({ name: 'Solo' });
    db.metaDown = false;
    await codes();
    expect(db.meta.get('owner_id')).toBe(SOLO);
  });

  it('a kept value that is not a Discord id is ignored', async () => {
    const LIVE = '555555555555555555';
    db.users.set(LIVE, 'Live');
    db.meta.set('owner_id', 'x');
    vi.mocked(ownerId).mockResolvedValue(LIVE);
    expect(archiveBy(await codes())).toEqual({ name: 'Live' });
    expect(db.meta.get('owner_id')).toBe(LIVE);
  });

  it('cards from the stored preview', async () => {
    db.games.set(ME, { game_name: 'Ben 620km/h', game_icon: 7, game_prestige: 0, game_level: 3 });
    await send({ ...FREE, code: 'A1' });
    const plain = await codes();
    expect(entryOf(plain, 'PF_Trial', '999999').by).toEqual({ name: 'Ben 620km/h', icon: 7, prestige: 0, level: 3 });
    expect(plain.contributors).toEqual([CREDITED_ROW, { name: 'Ben 620km/h', count: 1, icon: 7, prestige: 0, level: 3 }]);
  });

  it('the version changes with a vote and matches the session codesVersion', async () => {
    const before = await codes();
    as(OTHER);
    await send({ ...BASE, vote: 'up' });
    as(ME);
    const after = await codes();
    expect(after.version).not.toBe(before.version);
    const session = (await (await sessionGET(new Request('https://x.test/api/session'))).json()) as { codesVersion: string };
    expect(session.codesVersion).toBe(after.version);
  });

  it('the auth answer passes through', async () => {
    vi.mocked(authenticate).mockResolvedValue({ ok: false, response: new Response('{"ok":false,"reason":"signed-out"}', { status: 401 }) });
    expect((await codesGET(new Request('https://x.test/api/codes'))).status).toBe(401);
  });
});

describe('seedless contributions', () => {
  it('adds a seedless code, posts it and lists it without metadata', async () => {
    expect(await send({ trial: 'PF_Trial', seed: '', code: 'S4601' })).toEqual({ status: 200, body: { status: 'added' } });
    expect(db.contributions).toContainEqual({ discord_id: ME, trial: 'PF_Trial', seed: '', code: 'S4601', status: 'added' });
    expect(post).toHaveBeenCalledWith('DISCORD_CONTRIB_CHANNEL_ID', `<@${ME}> added a code: Locksock The Warden (no seed) -> \`S4601\``);
    expect(seedlessOf(await codes(), 'PF_Trial')).toEqual([{ trial: 'PF_Trial', seed: '', code: 'S4601' }]);
  });
  it('counts a code once when the same player saves it seeded and then seedless', async () => {
    await send({ ...FREE, code: 'S4603' });
    expect(await send({ trial: 'PF_Trial', seed: '', code: 's4603' })).toEqual({ status: 200, body: { status: 'same' } });
    expect((await codes()).contributors.find((c) => c.name === 'Ben')?.count).toBe(1);
  });
  it('a seedless same row adds nothing to the count, in either order', async () => {
    as(OTHER);
    await send({ trial: 'PF_Trial', seed: '', code: 'S4601' });
    as(ME);
    await send({ trial: 'PF_Trial', seed: '', code: 'S4601' });
    expect((await codes()).contributors.find((c) => c.name === 'Ben')).toBeUndefined();
    await send({ ...FREE, code: 'S4601' });
    expect((await codes()).contributors.find((c) => c.name === 'Ben')?.count).toBe(1);
  });
  it('lists several seedless codes of one trial', async () => {
    await send({ trial: 'PF_Trial', seed: '', code: 'S4601' });
    await send({ trial: 'PF_Trial', seed: '', code: 'S4602' });
    expect(seedlessOf(await codes(), 'PF_Trial').map((x) => x.code)).toEqual(['S4601', 'S4602']);
  });
  it('answers the same seedless code again with same: no post, no vote, one same row', async () => {
    await send({ trial: 'PF_Trial', seed: '', code: 'abc' });
    as(OTHER);
    expect(await send({ trial: 'pf_trial', seed: '', code: 'ABC' })).toEqual({ status: 200, body: { status: 'same' } });
    await send({ trial: 'PF_Trial', seed: '', code: 'abc' });
    expect(post).toHaveBeenCalledTimes(1);
    expect(db.votes).toEqual([]);
    expect(db.contributions.filter((c) => c.discord_id === OTHER)).toEqual([{ discord_id: OTHER, trial: 'pf_trial', seed: '', code: 'ABC', status: 'same' }]);
  });
  it('answers same for a code the trial holds with a seed and never lists it seedless', async () => {
    as(OTHER);
    await send({ ...FREE, code: 'abc' });
    as(ME);
    expect(await send({ trial: 'PF_Trial', seed: '', code: 'ABC' })).toEqual({ status: 200, body: { status: 'same' } });
    expect(seedlessOf(await codes(), 'PF_Trial')).toEqual([]);
    expect(db.votes).toEqual([]);
  });
  it('answers same for a code the archive holds with a seed: no post, no vote row', async () => {
    expect(await send({ trial: 'PF_Trial', seed: '', code: '4601' })).toEqual({ status: 200, body: { status: 'same' } });
    expect(post).not.toHaveBeenCalled();
    expect(db.votes).toEqual([]);
    expect(db.contributions).toEqual([{ discord_id: ME, trial: 'PF_Trial', seed: '', code: '4601', status: 'same' }]);
    expect(seedlessOf(await codes(), 'PF_Trial')).toEqual([]);
  });
  it('refuses a vote on a seedless code', async () => {
    expect(await send({ trial: 'PF_Trial', seed: '', code: 'S4601', vote: 'up' })).toEqual({ status: 400, body: { error: 'invalid' } });
  });
  it('counts each seedless code once on the contributors list and changes the version', async () => {
    const before = (await codes()).version;
    await send({ trial: 'PF_Trial', seed: '', code: 'S4601' });
    await send({ trial: 'PF_Trial', seed: '', code: 'S4602' });
    await send({ ...FREE, code: 'S4603' });
    const after = await codes();
    expect(after.version).not.toBe(before);
    expect(after.contributors.find((c) => c.name === 'Ben')?.count).toBe(3);
  });
});

describe('POST /api/contribute?op=withdraw', () => {
  const wd = async (body: unknown, method = 'POST') => {
    const res = await contributePOST(new Request('https://x.test/api/contribute?op=withdraw', { method, body: typeof body === 'string' ? body : JSON.stringify(body) }));
    return { status: res.status, body: (await res.json()) as Record<string, unknown> };
  };
  const seedRows = () => {
    db.contributions.push(
      { discord_id: ME, trial: 'PF_Trial', seed: '2002', code: 'A1', status: 'added' },
      { discord_id: ME, trial: 'PF_Trial', seed: '3003', code: 'B2', status: 'same' },
      { discord_id: ME, trial: 'PF_Trial', seed: '4004', code: 'C3', status: 'conflict' },
      { discord_id: OTHER, trial: 'PF_Trial', seed: '2002', code: 'Z9', status: 'conflict' },
      { discord_id: OTHER, trial: 'PF_Trial', seed: '5005', code: 'D4', status: 'added' },
    );
  };

  it('withdraws a seedless code by trial and code, code case ignored, leaving other rows', async () => {
    await send({ trial: 'PF_Trial', seed: '', code: 'ABC' });
    await send({ trial: 'PF_Trial', seed: '', code: 'S4602' });
    as(OTHER);
    await send({ trial: 'PF_Trial', seed: '', code: 'abc' });
    as(ME);
    vi.mocked(post).mockClear();
    expect(await wd({ trial: 'PF_Trial', seed: '', code: 'abc' })).toEqual({ status: 200, body: { ok: true, removed: 1 } });
    expect(db.contributions.map((c) => [c.discord_id, c.code])).toEqual([[ME, 'S4602'], [OTHER, 'abc']]);
    expect(post).toHaveBeenCalledWith('DISCORD_CONTRIB_CHANNEL_ID', `<@${ME}> withdrew their code: Locksock The Warden (no seed) -> \`abc\``);
  });
  it('a seeded withdraw leaves seedless rows; withdraw-all takes them', async () => {
    await send({ trial: 'PF_Trial', seed: '', code: 'S4601' });
    await send({ ...FREE, code: '4602' });
    expect((await wd({ trial: 'PF_Trial', seed: '999999' })).body).toEqual({ ok: true, removed: 1 });
    expect(db.contributions.map((c) => c.seed)).toEqual(['']);
    expect((await wd({ all: true })).body).toEqual({ ok: true, removed: 1 });
    expect(db.contributions).toEqual([]);
  });
  it('withdrawing a seedless same row removes it and posts nothing', async () => {
    db.contributions.push({ discord_id: ME, trial: 'PF_Trial', seed: '', code: 'abc', status: 'same' });
    expect(await wd({ trial: 'PF_Trial', seed: '', code: 'ABC' })).toEqual({ status: 200, body: { ok: true, removed: 1 } });
    expect(db.contributions).toEqual([]);
    expect(post).not.toHaveBeenCalled();
  });
  it('refuses a seedless withdraw without a code', async () => {
    for (const body of [{ trial: 'PF_Trial', seed: '' }, { trial: 'PF_Trial', seed: '', code: '' }])
      expect((await wd(body)).status).toBe(400);
  });

  it('a key removes only the caller rows of that key, trial without case, and counts them', async () => {
    seedRows();
    db.votes.push({ discord_id: OTHER, trial: 'PF_Trial', seed: '2002', code: 'A1', vote: 1, at: 1 });
    expect(await wd({ trial: 'pf_trial', seed: '2002' })).toEqual({ status: 200, body: { ok: true, removed: 1 } });
    expect(db.contributions.map((c) => `${c.discord_id}|${c.seed}`)).toEqual([`${ME}|3003`, `${ME}|4004`, `${OTHER}|2002`, `${OTHER}|5005`]);
    expect(db.votes).toHaveLength(1);
    expect(await wd({ trial: 'PF_Trial', seed: '2002' })).toEqual({ status: 200, body: { ok: true, removed: 0 } });
  });

  it('all removes every caller row of every status and none of the others', async () => {
    seedRows();
    db.votes.push({ discord_id: ME, trial: 'PF_Trial', seed: '2002', code: 'A1', vote: 1, at: 1 });
    expect(await wd({ all: true })).toEqual({ status: 200, body: { ok: true, removed: 3 } });
    expect(db.contributions.map((c) => c.discord_id)).toEqual([OTHER, OTHER]);
    expect(db.votes).toHaveLength(1);
  });

  it('every invalid body is 400 and deletes nothing', async () => {
    seedRows();
    const bad: unknown[] = [
      'not json', '', null, [], 5, {}, { all: false }, { all: 'true' }, { all: 1 }, { all: true, trial: 'PF_Trial', seed: '2002' },
      { trial: 'PF_Trial' }, { seed: '2002' }, { trial: 'PF_Trial', seed: '2003' }, { trial: 'PF_Trial', seed: 2002 }, { trial: 'x', seed: '2002' },
      { trial: 'PF Trial', seed: '2002' }, { trial: 'PF_Trial', seed: '1001001' }, { trial: 'PF_Trial', seed: '0' }, { trial: 'PF_Trial', seed: '2002', code: 'A1' },
    ];
    for (const b of bad) expect(await wd(b as never), JSON.stringify(b)).toEqual({ status: 400, body: { error: 'invalid' } });
    expect(db.contributions).toHaveLength(5);
  });

  it('the auth answer passes through and nothing is deleted', async () => {
    seedRows();
    vi.mocked(authenticate).mockResolvedValue({ ok: false, response: new Response('{"ok":false,"reason":"signed-out"}', { status: 401 }) });
    expect((await wd({ all: true })).status).toBe(401);
    expect(db.contributions).toHaveLength(5);
  });

  it('posts to #contributor only when an added row went', async () => {
    seedRows();
    await wd({ trial: 'PF_Trial', seed: '3003' });
    await wd({ trial: 'PF_Trial', seed: '4004' });
    expect(post).not.toHaveBeenCalled();
    seedRows();
    await wd({ trial: 'PF_Trial', seed: '2002' });
    expect(post).toHaveBeenCalledTimes(1);
    expect(post).toHaveBeenCalledWith('DISCORD_CONTRIB_CHANNEL_ID', msgWithdrew(ME, 'PF_Trial', '2002'));
    vi.mocked(post).mockClear();
    db.contributions.push({ discord_id: ME, trial: 'PF_Trial', seed: '6006', code: 'E5', status: 'added' });
    await wd({ all: true });
    expect(post).toHaveBeenCalledWith('DISCORD_CONTRIB_CHANNEL_ID', msgWithdrewAll(ME, 1));
    vi.mocked(post).mockClear();
    await wd({ all: true });
    expect(post).not.toHaveBeenCalled();
  });

  it('withdrawing an added code removes it from the merged codes and contributors and changes the version', async () => {
    db.contributions.push({ discord_id: OTHER, trial: 'PF_Trial', seed: '2002', code: 'A1', status: 'added' });
    const before = await codes();
    expect(entryOf(before, 'PF_Trial', '2002')?.code).toBe('A1');
    expect(before.contributors.some((c) => c.name === 'Veli')).toBe(true);
    as(OTHER);
    expect((await wd({ trial: 'PF_Trial', seed: '2002' })).body).toEqual({ ok: true, removed: 1 });
    as(ME);
    const after = await codes();
    expect(after.entries.find((e) => e.trial === 'PF_Trial' && e.seed === '2002')).toBeUndefined();
    expect(after.contributors.some((c) => c.name === 'Veli')).toBe(false);
    expect(after.version).not.toBe(before.version);
  });
});
