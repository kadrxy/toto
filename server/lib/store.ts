import base from '../data/community.json' with { type: 'json' };
import { OWNER_ID_KEY, sql } from './db.js';
import { knownOwner, ownerId } from './discord.js';
import {
  buildCodes,
  creditedIds,
  keyOf,
  mergeCommunity,
  pickBaseEntries,
  pickCredits,
  tally,
  type AddedRow,
  type CodeEntry,
  type CodesAnswer,
  type CreditedPerson,
  type MergedEntry,
  type OwnerPerson,
  type Person,
  type Tally,
  type VoteRow,
} from './community.js';

const baseEntries = pickBaseEntries(base);
const credits = pickCredits(base);
const creditIds = creditedIds(baseEntries);

/** The people the archive credits (`by`): their `users` row, else the archive's name for them (one query, none without credits). */
async function creditedRows(): Promise<CreditedPerson[]> {
  if (creditIds.length === 0) return [];
  const rows = (await sql()`SELECT discord_id, name, game_name, game_icon, game_prestige, game_level FROM users
    WHERE discord_id = ANY(${creditIds}::text[])`) as CreditedPerson[];
  const byId = new Map(rows.map((r) => [r.discord_id, r]));
  return creditIds.map((id) => byId.get(id) ?? { discord_id: id, name: credits.get(id) ?? null });
}

/** Every accepted contribution, oldest first, with the contributor's stored name and Outlast preview. */
async function addedRows(): Promise<AddedRow[]> {
  return (await sql()`SELECT c.trial, c.seed, c.code, c.discord_id, u.name, u.game_name, u.game_icon, u.game_prestige, u.game_level
    FROM contributions c LEFT JOIN users u ON u.discord_id = c.discord_id
    WHERE c.status = 'added' ORDER BY c.id`) as AddedRow[];
}

/** Every `added` and `same` contribution row, oldest first, for the contributors list (one person counts a key once; a seedless `same` row counts nothing). */
async function confirmedRows(): Promise<AddedRow[]> {
  return (await sql()`SELECT c.trial, c.seed, c.code, c.discord_id, c.status, u.name, u.game_name, u.game_icon, u.game_prestige, u.game_level
    FROM contributions c LEFT JOIN users u ON u.discord_id = c.discord_id
    WHERE c.status IN ('added', 'same') ORDER BY c.id`) as AddedRow[];
}

/** The current code per (trial, seed), with the `discord_id` of the `added` contribution that gave it (for the archive its `by`, else the owner's). */
export async function mergedCodes(): Promise<MergedEntry[]> {
  const [added, owner] = await Promise.all([addedRows(), ownerRow()]);
  return mergeCommunity(baseEntries, added, owner?.discord_id);
}

/** Every vote, oldest first. */
async function voteRows(): Promise<VoteRow[]> {
  return (await sql()`SELECT discord_id, trial, seed, code, vote FROM votes ORDER BY at, discord_id`) as VoteRow[];
}

/** How long a codes answer waits for the owner lookup (cached per instance after the first success). */
const OWNER_WAIT_MS = 2000;

/** The owner's id, or null when the lookup fails or takes longer than OWNER_WAIT_MS (it goes on and is cached). */
async function ownerSoon(): Promise<string | null> {
  let timer: ReturnType<typeof setTimeout> | undefined;
  const late = new Promise<null>((resolve) => {
    timer = setTimeout(() => resolve(null), OWNER_WAIT_MS);
  });
  try {
    return await Promise.race([ownerId().catch(() => null), late]);
  } finally {
    clearTimeout(timer);
  }
}

const SNOWFLAKE = /^[0-9]{5,25}$/;

/** The owner id `meta` holds as far as this instance knows (read or written by it), so each instance writes it once. */
let storedOwner: string | null = null;

/** Keeps a looked-up owner id in `meta` (only when it differs from what this instance last saw there). Never throws. */
async function rememberOwner(id: string): Promise<void> {
  if (storedOwner === id) return;
  try {
    await sql()`INSERT INTO meta (key, value) VALUES (${OWNER_ID_KEY}, ${id})
      ON CONFLICT (key) DO UPDATE SET value = EXCLUDED.value WHERE meta.value IS DISTINCT FROM EXCLUDED.value`;
    storedOwner = id;
  } catch {
    // the next answer tries again
  }
}

/**
 * The owner id for the owner card: the one this instance already looked up; else the one kept in `meta` (no wait for
 * Discord, whose lookup then runs in the background for the next answer); else a lookup capped at OWNER_WAIT_MS. So the
 * card, and the codes version with it, stays the same while Discord is slow or down. Display only: access never reads it.
 */
async function ownerForCard(): Promise<string | null> {
  const known = knownOwner();
  if (known !== null) return known;
  const rows = (await sql()`SELECT value FROM meta WHERE key = ${OWNER_ID_KEY}`) as { value: unknown }[];
  const kept = rows[0]?.value;
  if (typeof kept === 'string' && SNOWFLAKE.test(kept)) {
    storedOwner = kept;
    void ownerId();
    return kept;
  }
  return ownerSoon();
}

/** The app owner's `users` row and id for the owner card and the archive, or null (no row, or the owner not known). */
async function ownerRow(): Promise<OwnerPerson | null> {
  const id = await ownerForCard();
  if (id === null) return null;
  const [rows] = await Promise.all([
    sql()`SELECT name, game_name, game_icon, game_prestige, game_level FROM users WHERE discord_id = ${id}`,
    rememberOwner(id),
  ]);
  const row = (rows as Person[])[0];
  return row ? { ...row, discord_id: id } : null;
}

/** The `/api/codes` answer for one caller (its `version` is also the session's `codesVersion`). */
export async function communityFor(caller: string): Promise<CodesAnswer> {
  const [added, confirmed, votes, owner, credited] = await Promise.all([addedRows(), confirmedRows(), voteRows(), ownerRow(), creditedRows()]);
  return buildCodes(baseEntries, added, votes, caller, owner, confirmed, credited);
}

/** Records that the sender confirmed an existing code (`same`), once per person and (trial, seed) with an `added` or `same` row. */
export async function recordConfirm(sender: string, c: { trial: string; seed: string; code: string }): Promise<void> {
  if (c.seed === '') {
    // Seedless: once per person, trial and code (case ignored).
    await sql()`INSERT INTO contributions (discord_id, trial, seed, code, status)
      SELECT ${sender}, ${c.trial}, '', ${c.code}, 'same'
      WHERE NOT EXISTS (SELECT 1 FROM contributions WHERE discord_id = ${sender} AND lower(trial) = lower(${c.trial}) AND seed = '' AND lower(code) = lower(${c.code}) AND status IN ('added', 'same'))`;
    return;
  }
  await sql()`INSERT INTO contributions (discord_id, trial, seed, code, status)
    SELECT ${sender}, ${c.trial}, ${c.seed}, ${c.code}, 'same'
    WHERE NOT EXISTS (SELECT 1 FROM contributions WHERE discord_id = ${sender} AND lower(trial) = lower(${c.trial}) AND seed = ${c.seed} AND status IN ('added', 'same'))`;
}

/** Sets (1, -1) or clears (0) a voter's vote on an entry's current code; the entry's own trial spelling is stored. */
export async function setVote(voter: string, entry: CodeEntry, vote: -1 | 0 | 1): Promise<void> {
  const q = sql();
  if (vote === 0) {
    await q`DELETE FROM votes WHERE discord_id = ${voter} AND trial = ${entry.trial} AND seed = ${entry.seed}`;
    return;
  }
  await q`INSERT INTO votes (discord_id, trial, seed, code, vote) VALUES (${voter}, ${entry.trial}, ${entry.seed}, ${entry.code}, ${vote})
    ON CONFLICT (discord_id, trial, seed) DO UPDATE SET code = EXCLUDED.code, vote = EXCLUDED.vote, at = now()`;
}

/** True only the first time this voter marks this code of the entry as wrong (one #contributor post per person and code). */
export async function firstWrongMark(voter: string, entry: CodeEntry): Promise<boolean> {
  const rows = (await sql()`INSERT INTO vote_posts (discord_id, trial, seed, code)
    VALUES (${voter}, ${entry.trial}, ${entry.seed}, ${entry.code.toLowerCase()})
    ON CONFLICT DO NOTHING RETURNING 1 AS first`) as unknown[];
  return rows.length > 0;
}

/**
 * Deletes the caller's own contribution rows (every status) for one key (trial without case, seed exact; for a seedless key
 * the code too, without case), or all of them.
 * Votes stay. Nothing is cached in memory: the codes answer and its version are computed from the tables on each request,
 * so the next `/api/codes` and session check already show the change. Returns how many rows went and how many were `added`.
 */
export async function withdrawOwn(caller: string, key: { trial: string; seed: ''; code: string } | { trial: string; seed: string } | null): Promise<{ removed: number; added: number }> {
  const q = sql();
  const rows = (key && 'code' in key
    ? await q`DELETE FROM contributions WHERE discord_id = ${caller} AND lower(trial) = lower(${key.trial}) AND seed = '' AND lower(code) = lower(${key.code}) RETURNING status`
    : key
      ? await q`DELETE FROM contributions WHERE discord_id = ${caller} AND lower(trial) = lower(${key.trial}) AND seed = ${key.seed} RETURNING status`
      : await q`DELETE FROM contributions WHERE discord_id = ${caller} RETURNING status`) as { status: string }[];
  return { removed: rows.length, added: rows.filter((r) => r.status === 'added').length };
}

/** The counts on an entry's current code, and the caller's own vote. */
export async function votesOn(entry: MergedEntry, caller: string): Promise<Tally> {
  const rows = (await sql()`SELECT discord_id, trial, seed, code, vote FROM votes WHERE seed = ${entry.seed} ORDER BY at, discord_id`) as VoteRow[];
  return tally([entry], rows, caller).get(keyOf(entry.trial, entry.seed)) ?? { up: 0, down: 0 };
}
