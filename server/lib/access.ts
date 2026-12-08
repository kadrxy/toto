import { sql } from './db.js';
import { ownerId } from './discord.js';

/** In the allowlist (the database only; the owner is checked apart). */
export async function isAllowed(id: string): Promise<boolean> {
  const rows = (await sql()`SELECT 1 AS hit FROM allowed WHERE discord_id = ${id}`) as unknown[];
  return rows.length > 0;
}

/** Allowed to use the app: in the allowlist, or the app owner (asked only when the list says no). */
export async function mayUse(id: string): Promise<boolean> {
  return (await isAllowed(id)) || id === (await ownerId());
}

/** Adds a user; true when the row is new. */
export async function allow(id: string): Promise<boolean> {
  const rows = (await sql()`INSERT INTO allowed (discord_id) VALUES (${id}) ON CONFLICT (discord_id) DO NOTHING RETURNING discord_id`) as unknown[];
  return rows.length > 0;
}

/** Removes a user (their devices stay; the next session check answers no-role); true when a row was removed. */
export async function disallow(id: string): Promise<boolean> {
  const rows = (await sql()`DELETE FROM allowed WHERE discord_id = ${id} RETURNING discord_id`) as unknown[];
  return rows.length > 0;
}

/** The allowlist, oldest first. */
export async function allowedIds(): Promise<string[]> {
  const rows = (await sql()`SELECT discord_id FROM allowed ORDER BY added_at, discord_id`) as { discord_id: string }[];
  return rows.map((r) => r.discord_id);
}
