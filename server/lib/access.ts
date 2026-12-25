import { sql } from './db.js';

// The `allowed` table: the contributor permission (writing to the community data). Signing in needs no row.

/** Adds a user; true when the row is new. */
export async function allow(id: string): Promise<boolean> {
  const rows = (await sql()`INSERT INTO allowed (discord_id) VALUES (${id}) ON CONFLICT (discord_id) DO NOTHING RETURNING discord_id`) as unknown[];
  return rows.length > 0;
}

/** Removes a user's contributor permission (their sign-in and devices stay); true when a row was removed. */
export async function disallow(id: string): Promise<boolean> {
  const rows = (await sql()`DELETE FROM allowed WHERE discord_id = ${id} RETURNING discord_id`) as unknown[];
  return rows.length > 0;
}

/** The users with the contributor permission (the `allowed` rows), oldest first. */
export async function allowedIds(): Promise<string[]> {
  const rows = (await sql()`SELECT discord_id FROM allowed ORDER BY added_at, discord_id`) as { discord_id: string }[];
  return rows.map((r) => r.discord_id);
}
