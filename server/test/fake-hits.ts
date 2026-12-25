import type { Handler } from './fake-sql.js';

/**
 * A model of the `rate_hits` table for fake-sql: it answers the throttle's one upsert (the user's rows of earlier windows
 * go, then the hit of this window is counted and returned) and nothing else (`null`, so a caller can chain handlers).
 */
export function fakeHits(): { rows: Map<string, number>; handler: (text: string, values: unknown[]) => unknown[] | null } {
  const rows = new Map<string, number>();
  const handler = (text: string, values: unknown[]): unknown[] | null => {
    if (!text.startsWith('WITH gone AS (DELETE FROM rate_hits')) return null;
    const [user, before, user2, bucket, window] = values as string[];
    for (const key of [...rows.keys()]) {
      const [u, , w] = JSON.parse(key) as string[];
      // ISO times of one format compare as text.
      if (u === user && w < before) rows.delete(key);
    }
    const key = JSON.stringify([user2, bucket, window]);
    const hits = (rows.get(key) ?? 0) + 1;
    rows.set(key, hits);
    return [{ hits }];
  };
  return { rows, handler };
}

/** Chains handlers: the first answer that is not null wins; none gives no rows. */
export const chain =
  (...handlers: ((text: string, values: unknown[]) => unknown[] | null)[]): Handler =>
  (text, values) => {
    for (const h of handlers) {
      const r = h(text, values);
      if (r !== null) return r;
    }
    return [];
  };
