import { authenticate } from '../lib/auth.js';
import { json } from '../lib/http.js';
import { listNotes } from '../lib/notes.js';
import { communityFor } from '../lib/store.js';

/**
 * Plain GET: { version, entries: [{trial, seed, code, by?, up, down, mine?}], contributors: [{name, count, icon?, prestige?, level?}] }
 * per caller; `by` is a card {name, icon?, prestige?, level?}. `?op=notes`: { ok: true, notes: Note[] }. Any other op: 400.
 */
export async function GET(req: Request): Promise<Response> {
  const auth = await authenticate(req);
  if (!auth.ok) return auth.response;
  const op = new URL(req.url).searchParams.get('op');
  if (op === null) return json(await communityFor(auth.user.id));
  if (op === 'notes') return json({ ok: true, notes: await listNotes() });
  return json({ ok: false, reason: 'invalid' }, 400);
}
