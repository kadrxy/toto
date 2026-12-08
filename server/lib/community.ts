import { createHash } from 'node:crypto';
import { cleanName } from './security.js';

export interface CodeEntry {
  trial: string;
  seed: string;
  code: string;
}

/** A merged entry; `discordId` is the contributor whose `added` row gave the code, or the app owner for the base archive (absent when the owner is not known). */
export interface MergedEntry extends CodeEntry {
  discordId?: string;
}

/** A `users` row as far as a player card needs it (each column null when unknown, absent without a row). */
export interface Person {
  name?: string | null;
  game_name?: string | null;
  game_icon?: number | string | null;
  game_prestige?: number | string | null;
  game_level?: number | string | null;
}

/** An accepted contribution (`status = 'added'`), oldest first, with the contributor's `users` columns. */
export interface AddedRow extends CodeEntry, Person {
  discord_id: string;
}

/** A player as the app shows them: the in-game name, else the Discord name; the rest only when the stats preview gave it. */
export interface PlayerCard {
  name: string;
  icon?: number;
  prestige?: number;
  level?: number;
}

/** A `votes` row: `vote` is 1 (up) or -1 (down). */
export interface VoteRow {
  discord_id: string;
  trial: string;
  seed: string;
  code: string;
  vote: number;
}

export interface Tally {
  up: number;
  down: number;
  mine?: 'up' | 'down';
}

/** One `/api/codes` entry. The first three fields and their order are what the 1.1.0/1.2.0 app reads. */
export interface CodesEntry extends CodeEntry {
  by?: PlayerCard;
  up: number;
  down: number;
  mine?: 'up' | 'down';
  /** True when the caller contributed this code (absent otherwise, never false). */
  own?: true;
}

/** One person on the contributors list; keys in the order `name, count, icon, prestige, level`. */
export interface Contributor {
  name: string;
  count: number;
  icon?: number;
  prestige?: number;
  level?: number;
}

export interface CodesAnswer {
  version: string;
  entries: CodesEntry[];
  contributors: Contributor[];
  /** The app owner's card; absent when the owner has no `users` row (or is not known). */
  owner?: PlayerCard;
}

const UNKNOWN_NAME = 'bilinmeyen';
export const MAX_CONTRIBUTORS = 500;

/** A whole number in 0..max (a SMALLINT may come back as a number or a digit string), else undefined. */
function small(v: unknown, max: number): number | undefined {
  const n = typeof v === 'string' && /^[0-9]{1,3}$/.test(v) ? Number(v) : v;
  return typeof n === 'number' && Number.isInteger(n) && n >= 0 && n <= max ? n : undefined;
}

/** The card of a `users` row: `game_name` (32) else `name` (64), cleaned again; icon 0..99, prestige and level 0..999. */
export function cardOf(p: Person): PlayerCard {
  const icon = small(p.game_icon, 99);
  const prestige = small(p.game_prestige, 999);
  const level = small(p.game_level, 999);
  return {
    name: cleanName(p.game_name, 32) || cleanName(p.name, 64) || UNKNOWN_NAME,
    ...(icon !== undefined ? { icon } : {}),
    ...(prestige !== undefined ? { prestige } : {}),
    ...(level !== undefined ? { level } : {}),
  };
}

export const keyOf = (trial: string, seed: string): string => `${trial.toLowerCase()}|${seed}`;

/** Two codes are the same code when they match ignoring case (the contribution rule). */
export const sameCode = (a: string, b: string): boolean => a.toLowerCase() === b.toLowerCase();

/** The app owner's `users` row with the owner's Discord id (the base archive is credited to it). */
export interface OwnerPerson extends Person {
  discord_id?: string;
}

/**
 * Base file wins over accepted contributions on a key conflict; first contribution wins among contributions. The base
 * archive is credited to `archiveBy` (the app owner) when given.
 */
export function mergeCommunity(base: CodeEntry[], accepted: AddedRow[], archiveBy?: string): MergedEntry[] {
  const seen = new Set<string>();
  const out: MergedEntry[] = [];
  for (const e of base) {
    const k = keyOf(e.trial, e.seed);
    if (seen.has(k)) continue;
    seen.add(k);
    out.push({ trial: e.trial, seed: e.seed, code: e.code, ...(archiveBy !== undefined ? { discordId: archiveBy } : {}) });
  }
  for (const e of accepted) {
    const k = keyOf(e.trial, e.seed);
    if (seen.has(k)) continue;
    seen.add(k);
    out.push({ trial: e.trial, seed: e.seed, code: e.code, discordId: e.discord_id });
  }
  return out;
}

/** 12 hex characters of the SHA-1 of the JSON of everything the caller receives. */
export function codesVersion(value: unknown): string {
  return createHash('sha1').update(JSON.stringify(value)).digest('hex').slice(0, 12);
}

export function pickBaseEntries(file: unknown): CodeEntry[] {
  const raw = (file as { entries?: unknown })?.entries;
  if (!Array.isArray(raw)) return [];
  const out: CodeEntry[] = [];
  for (const e of raw) {
    if (e && typeof e.trial === 'string' && typeof e.seed === 'string' && typeof e.code === 'string') {
      out.push({ trial: e.trial, seed: e.seed, code: e.code });
    }
  }
  return out;
}

export function findEntry<T extends CodeEntry>(merged: T[], trial: string, seed: string): T | undefined {
  const k = keyOf(trial, seed);
  return merged.find((e) => keyOf(e.trial, e.seed) === k);
}

export type ContributionVerdict<T extends CodeEntry = CodeEntry> =
  | { status: 'same'; entry: T }
  | { status: 'conflict'; existing: string }
  | { status: 'added' };

export function judgeContribution<T extends CodeEntry>(merged: T[], c: CodeEntry): ContributionVerdict<T> {
  const hit = findEntry(merged, c.trial, c.seed);
  if (!hit) return { status: 'added' };
  if (sameCode(hit.code, c.code)) return { status: 'same', entry: hit };
  return { status: 'conflict', existing: hit.code };
}

/**
 * Vote counts per entry key. A vote counts only while its code is the entry's current code and its voter is not the
 * entry's contributor (an old vote from before the entry became theirs); rows come oldest first and the last row of a
 * voter for a key wins. `mine` is the caller's counted vote.
 */
export function tally(entries: MergedEntry[], votes: VoteRow[], caller: string): Map<string, Tally> {
  const current = new Map(entries.map((e) => [keyOf(e.trial, e.seed), e]));
  const last = new Map<string, VoteRow>();
  for (const v of votes) last.set(`${v.discord_id}|${keyOf(v.trial, v.seed)}`, v);
  const out = new Map<string, Tally>();
  for (const v of last.values()) {
    const k = keyOf(v.trial, v.seed);
    const entry = current.get(k);
    const vote = Number(v.vote);
    if (entry === undefined || !sameCode(entry.code, v.code) || v.discord_id === entry.discordId || (vote !== 1 && vote !== -1)) continue;
    const t = out.get(k) ?? { up: 0, down: 0 };
    if (vote === 1) t.up++;
    else t.down++;
    if (v.discord_id === caller) t.mine = vote === 1 ? 'up' : 'down';
    out.set(k, t);
  }
  return out;
}

const order = (a: string, b: string): number => (a < b ? -1 : a > b ? 1 : 0);

/**
 * Everyone with at least one `added` or `same` contribution row (at most `limit`), most first; ties by the shown name
 * (case-insensitive, then exact), then id. A person's count is the number of distinct (trial, seed) keys among their rows.
 */
export function contributorsOf(rows: AddedRow[], limit = MAX_CONTRIBUTORS): Contributor[] {
  const people = new Map<string, { card: PlayerCard; keys: Set<string>; count: number }>();
  for (const r of rows) {
    const p = people.get(r.discord_id) ?? { card: cardOf(r), keys: new Set<string>(), count: 0 };
    p.keys.add(keyOf(r.trial, r.seed));
    p.count = p.keys.size;
    people.set(r.discord_id, p);
  }
  return [...people.entries()]
    .sort(
      ([ia, a], [ib, b]) =>
        b.count - a.count || order(a.card.name.toLowerCase(), b.card.name.toLowerCase()) || order(a.card.name, b.card.name) || order(ia, ib),
    )
    .slice(0, limit)
    .map(([, { card, count }]) => {
      const { name, ...rest } = card;
      return { name, count, ...rest };
    });
}

/**
 * The `/api/codes` answer for one caller; `version` hashes everything returned (entries, contributors, owner), so it is
 * per caller. `confirmed` is every `added` and `same` row (the contributors list); `added` alone gives `by` and `own`. `owner` is the app owner's `users` row, null when there is none.
 * With the owner's `discord_id` the base archive is the owner's: `by` the owner card, `own` for the owner, and every
 * archive key counts for the owner on the contributors list.
 */
export function buildCodes(
  base: CodeEntry[],
  added: AddedRow[],
  votes: VoteRow[],
  caller: string,
  owner: OwnerPerson | null = null,
  confirmed: AddedRow[] = added,
): CodesAnswer {
  const archiveBy = owner?.discord_id;
  const cards = new Map<string, PlayerCard>();
  if (owner && archiveBy !== undefined) cards.set(archiveBy, cardOf(owner));
  for (const r of added) if (!cards.has(r.discord_id)) cards.set(r.discord_id, cardOf(r));
  const merged = mergeCommunity(base, added, archiveBy);
  const counts = tally(merged, votes, caller);
  const entries = merged.map((e): CodesEntry => {
    const t = counts.get(keyOf(e.trial, e.seed));
    return {
      trial: e.trial,
      seed: e.seed,
      code: e.code,
      ...(e.discordId !== undefined ? { by: cards.get(e.discordId) ?? { name: UNKNOWN_NAME } } : {}),
      up: t?.up ?? 0,
      down: t?.down ?? 0,
      ...(t?.mine ? { mine: t.mine } : {}),
      ...(e.discordId !== undefined && e.discordId === caller ? { own: true as const } : {}),
    };
  });
  const archiveRows: AddedRow[] =
    owner && archiveBy !== undefined ? base.map((e) => ({ ...owner, trial: e.trial, seed: e.seed, code: e.code, discord_id: archiveBy })) : [];
  const contributors = contributorsOf([...archiveRows, ...confirmed]);
  const ownerCard = owner ? { owner: cardOf(owner) } : {};
  return { version: codesVersion({ entries, contributors, ...ownerCard }), entries, contributors, ...ownerCard };
}
