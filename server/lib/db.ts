import { neon } from '@neondatabase/serverless';
import { env } from './env.js';

/** `meta` keys. */
export const ALLOWLIST_SEEDED = 'allowlist_seeded';
export const COMMANDS_VERSION_KEY = 'commands_version';
/** The app owner's Discord id, kept for the owner card when Discord is slow or down (never used for access). */
export const OWNER_ID_KEY = 'owner_id';

let sqlInstance: ReturnType<typeof neon> | null = null;
let ready: Promise<void> | null = null;

export function sql(): ReturnType<typeof neon> {
  sqlInstance ??= neon(env('DATABASE_URL'));
  return sqlInstance;
}

export function ensureSchema(): Promise<void> {
  ready ??= (async () => {
    const q = sql();
    // A preview deployment may share the production database: it must not write the one-time seed (or its marker) early.
    const seed = process.env.VERCEL_ENV !== 'preview';
    await q.transaction([
      q`SELECT pg_advisory_xact_lock(727274)`,
      q`CREATE TABLE IF NOT EXISTS users (
      discord_id TEXT PRIMARY KEY, name TEXT NOT NULL,
      first_seen TIMESTAMPTZ NOT NULL DEFAULT now(), last_seen TIMESTAMPTZ NOT NULL DEFAULT now())`,
      // The Outlast profile: the stats page to read (the owner's link is locked) and its last preview.
      q`ALTER TABLE users
      ADD COLUMN IF NOT EXISTS profile_url TEXT,
      ADD COLUMN IF NOT EXISTS profile_locked BOOLEAN NOT NULL DEFAULT false,
      ADD COLUMN IF NOT EXISTS game_name TEXT,
      ADD COLUMN IF NOT EXISTS game_icon SMALLINT,
      ADD COLUMN IF NOT EXISTS game_prestige SMALLINT,
      ADD COLUMN IF NOT EXISTS game_level SMALLINT,
      ADD COLUMN IF NOT EXISTS game_checked_at TIMESTAMPTZ`,
      q`CREATE TABLE IF NOT EXISTS devices (
      id BIGSERIAL PRIMARY KEY, discord_id TEXT NOT NULL, device_id TEXT NOT NULL, token_hash TEXT NOT NULL UNIQUE,
      created_at TIMESTAMPTZ NOT NULL DEFAULT now(), last_used TIMESTAMPTZ NOT NULL DEFAULT now(), revoked_at TIMESTAMPTZ)`,
      q`CREATE TABLE IF NOT EXISTS logins (
      id TEXT PRIMARY KEY, device_id TEXT NOT NULL, status TEXT NOT NULL DEFAULT 'pending',
      discord_id TEXT, name TEXT, token TEXT, reason TEXT,
      created_at TIMESTAMPTZ NOT NULL DEFAULT now(), expires_at TIMESTAMPTZ NOT NULL)`,
      q`CREATE TABLE IF NOT EXISTS contributions (
      id BIGSERIAL PRIMARY KEY, discord_id TEXT NOT NULL, trial TEXT NOT NULL, seed TEXT NOT NULL, code TEXT NOT NULL,
      status TEXT NOT NULL, created_at TIMESTAMPTZ NOT NULL DEFAULT now())`,
      q`CREATE TABLE IF NOT EXISTS downloads (
      ticket TEXT PRIMARY KEY, discord_id TEXT NOT NULL, version TEXT NOT NULL,
      created_at TIMESTAMPTZ NOT NULL DEFAULT now(), used_at TIMESTAMPTZ)`,
      q`CREATE TABLE IF NOT EXISTS votes (
      discord_id TEXT NOT NULL, trial TEXT NOT NULL, seed TEXT NOT NULL, code TEXT NOT NULL,
      vote SMALLINT NOT NULL CHECK (vote IN (-1, 1)), at TIMESTAMPTZ NOT NULL DEFAULT now(),
      PRIMARY KEY (discord_id, trial, seed))`,
      // One "marked as wrong" post per person and code (the code lowercased), whatever the toggling or the races.
      q`CREATE TABLE IF NOT EXISTS vote_posts (
      discord_id TEXT NOT NULL, trial TEXT NOT NULL, seed TEXT NOT NULL, code TEXT NOT NULL,
      PRIMARY KEY (discord_id, trial, seed, code))`,
      q`CREATE TABLE IF NOT EXISTS allowed (discord_id TEXT PRIMARY KEY, added_at TIMESTAMPTZ NOT NULL DEFAULT now())`,
      q`CREATE TABLE IF NOT EXISTS meta (key TEXT PRIMARY KEY, value TEXT NOT NULL)`,
      // One-time allowlist seed: everyone with an active device, so nobody signed in before 1.3.0 is locked out.
      // The marker row is written in the same transaction, so the seed never runs again (an `al` stays removed).
      ...(seed
        ? [
            q`INSERT INTO allowed (discord_id)
      SELECT DISTINCT discord_id FROM devices
      WHERE revoked_at IS NULL AND NOT EXISTS (SELECT 1 FROM meta WHERE key = ${ALLOWLIST_SEEDED})
      ON CONFLICT (discord_id) DO NOTHING`,
            q`INSERT INTO meta (key, value) VALUES (${ALLOWLIST_SEEDED}, now()::text) ON CONFLICT (key) DO NOTHING`,
          ]
        : []),
    ]);
  })().catch((e) => {
    ready = null;
    throw e;
  });
  return ready;
}
