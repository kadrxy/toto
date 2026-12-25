import { authenticate } from './auth.js';
import { post } from './discord.js';
import { json, readJson } from './http.js';
import { msgWithdrew, msgWithdrewAll, tick } from './messages.js';
import { mayContribute, notContributor } from './permission.js';
import { withdrawOwn } from './store.js';
import { validWithdrawal } from './validate.js';

/** body {trial, seed}, {trial, seed: '', code} or {all: true}: removes the caller's own contributions (never another player's); votes are kept. */
export async function withdrawPost(req: Request): Promise<Response> {
  const auth = await authenticate(req);
  if (!auth.ok) return auth.response;
  if (!(await mayContribute(auth.user))) return notContributor();
  const w = validWithdrawal(await readJson(req));
  if (!w) return json({ error: 'invalid' }, 400);

  const { removed, added } = await withdrawOwn(auth.user.id, w.all ? null : w);
  if (added > 0) {
    await post('DISCORD_CONTRIB_CHANNEL_ID', w.all ? msgWithdrewAll(auth.user.id, added) : msgWithdrew(auth.user.id, w.trial, w.seed, 'code' in w ? tick(w.code) : undefined));
  }
  return json({ ok: true, removed });
}
