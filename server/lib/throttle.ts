import { ensureSchema, sql } from './db.js';
import { json } from './http.js';

/** The fixed window every limit counts in: one clock hour (UTC). */
export const WINDOW_MS = 60 * 60 * 1000;

/** POST /api/download: a player presses İndir about once per release, so 5 an hour leaves room for retries. */
export const DOWNLOADS_PER_HOUR = 5;
/** GET /api/update reads (the info and the chunks): a release is about ten chunks and a client tries again every 5 minutes. */
export const UPDATE_READS_PER_HOUR = 200;
/** The last chunk of one version (the read that posts to #log): a client reads it once per release; 5 covers restarts. */
export const LAST_CHUNKS_PER_HOUR = 5;

/** A counter: its bucket name and the most hits one user may make in one window. */
export interface Limit {
  bucket: string;
  max: number;
}

export const DOWNLOAD: Limit = { bucket: 'download', max: DOWNLOADS_PER_HOUR };
export const UPDATE_READ: Limit = { bucket: 'update', max: UPDATE_READS_PER_HOUR };
/** `version` is the server's own release version (never a client value). */
export const lastChunk = (version: string): Limit => ({ bucket: `update-last:${version}`, max: LAST_CHUNKS_PER_HOUR });

/**
 * Counts one hit of `limit` for the user in the current window, in one statement that also drops the user's rows of
 * earlier windows (so the table holds about one hour). Null when the hit is within the limit; else the 429 to answer,
 * `{"ok":false,"reason":"limit"}` with `Retry-After` set to the seconds left in the window. Every hit counts, a refused
 * one too. Shared by every instance through the database (instances share no memory).
 */
export async function throttle(userId: string, limit: Limit): Promise<Response | null> {
  await ensureSchema();
  const now = Date.now();
  const start = Math.floor(now / WINDOW_MS) * WINDOW_MS;
  const window = new Date(start).toISOString();
  const rows = (await sql()`WITH gone AS (DELETE FROM rate_hits WHERE discord_id = ${userId} AND window_start < ${window}::timestamptz)
    INSERT INTO rate_hits (discord_id, bucket, window_start, hits) VALUES (${userId}, ${limit.bucket}, ${window}::timestamptz, 1)
    ON CONFLICT (discord_id, bucket, window_start) DO UPDATE SET hits = rate_hits.hits + 1
    RETURNING hits`) as { hits: number }[];
  if (Number(rows[0]?.hits) <= limit.max) return null;
  const res = json({ ok: false, reason: 'limit' }, 429);
  res.headers.set('retry-after', String(Math.max(1, Math.ceil((start + WINDOW_MS - now) / 1000))));
  return res;
}
