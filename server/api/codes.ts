import { authenticate } from '../lib/auth.js';
import { json } from '../lib/http.js';
import { communityFor } from '../lib/store.js';

/**
 * { version, entries: [{trial, seed, code, by?, up, down, mine?}], contributors: [{name, count, icon?, prestige?, level?}],
 * owner? }, per caller; `by` and `owner` are cards {name, icon?, prestige?, level?}.
 */
export async function GET(req: Request): Promise<Response> {
  const auth = await authenticate(req);
  if (!auth.ok) return auth.response;
  return json(await communityFor(auth.user.id));
}
