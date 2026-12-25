import { authenticate } from '../lib/auth.js';
import { findEntry, judgeContribution, sameCode } from '../lib/community.js';
import { sql } from '../lib/db.js';
import { post } from '../lib/discord.js';
import { json, readJson } from '../lib/http.js';
import { msgAdded, msgConflict, msgVotedWrong, tick } from '../lib/messages.js';
import { mayContribute, notContributor } from '../lib/permission.js';
import { firstWrongMark, mergedCodes, recordConfirm, setVote, votesOn } from '../lib/store.js';
import { withdrawPost } from '../lib/withdraw.js';
import { validContribution, type Contribution } from '../lib/validate.js';

const VOTES = { up: 1, down: -1, none: 0 } as const;

/** body {trial, seed, code, vote}: sets or clears the sender's vote on the current code; no contribution. */
async function vote(voter: string, c: Contribution, value: -1 | 0 | 1): Promise<Response> {
  const entry = findEntry(await mergedCodes(), c.trial, c.seed);
  // A code the sender contributed takes no votes from them: answered like a missing code.
  if (!entry || entry.discordId === voter) return json({ ok: false, reason: 'none' }, 404);
  if (!sameCode(entry.code, c.code)) return json({ ok: false, reason: 'stale' }, 409);
  await setVote(voter, entry, value);
  const { up, down } = await votesOn(entry, voter);
  // At most one "marked as wrong" post per person and code: toggling, repeats and double clicks post once.
  if (value === -1 && (await firstWrongMark(voter, entry))) {
    await post('DISCORD_CONTRIB_CHANNEL_ID', msgVotedWrong(voter, entry.trial, entry.seed, tick(entry.code), up, down));
  }
  return json({ status: 'voted', up, down });
}

export async function POST(req: Request): Promise<Response> {
  if (new URL(req.url).searchParams.get('op') === 'withdraw') return withdrawPost(req);
  const auth = await authenticate(req);
  if (!auth.ok) return auth.response;
  if (!(await mayContribute(auth.user))) return notContributor();
  const body = await readJson(req);
  const c = validContribution(body);
  if (!c) return json({ error: 'invalid' }, 400);

  if (Object.prototype.hasOwnProperty.call(body, 'vote')) {
    if (c.seed === '') return json({ error: 'invalid' }, 400);
    const v = (body as { vote: unknown }).vote;
    if (v !== 'up' && v !== 'down' && v !== 'none') return json({ error: 'invalid' }, 400);
    return vote(auth.user.id, c, VOTES[v]);
  }

  const q = sql();
  const today = (await q`SELECT count(*)::int AS n FROM contributions WHERE discord_id = ${auth.user.id} AND created_at > now() - interval '1 day'`) as { n: number }[];
  if (today[0].n >= 300) return json({ error: 'limit' }, 429);

  const verdict = judgeContribution(await mergedCodes(), c);
  if (verdict.status === 'same') {
    // Saving the code that is already there confirms it: an up vote by the sender, unless the sender contributed it (a seedless code takes no votes).
    if (c.seed !== '' && verdict.entry.discordId !== auth.user.id) await setVote(auth.user.id, verdict.entry, 1);
    // Confirming a code found in the game counts as a contribution (no Discord post).
    await recordConfirm(auth.user.id, c);
    return json({ status: 'same' });
  }

  await q`INSERT INTO contributions (discord_id, trial, seed, code, status)
          VALUES (${auth.user.id}, ${c.trial}, ${c.seed}, ${c.code}, ${verdict.status})`;
  const text = verdict.status === 'added'
    ? msgAdded(auth.user.id, c.trial, c.seed, tick(c.code))
    : msgConflict(auth.user.id, c.trial, c.seed, tick(c.code), tick(verdict.existing));
  await post('DISCORD_CONTRIB_CHANNEL_ID', text);
  return json({ status: verdict.status });
}
