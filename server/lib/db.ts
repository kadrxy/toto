import { neon } from '@neondatabase/serverless';
import { env } from './env.js';
import { FIRST_ROADMAP } from './roadmap.js';

/** `meta` keys. */
export const COMMANDS_VERSION_KEY = 'commands_version';
/** The app owner's Discord id, kept for the archive credit when Discord is slow or down (never used for access). */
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
      ADD COLUMN IF NOT EXISTS game_checked_at TIMESTAMPTZ,
      ADD COLUMN IF NOT EXISTS game_pending BOOLEAN NOT NULL DEFAULT false`,
      q`CREATE TABLE IF NOT EXISTS devices (
      id BIGSERIAL PRIMARY KEY, discord_id TEXT NOT NULL, device_id TEXT NOT NULL, token_hash TEXT NOT NULL UNIQUE,
      created_at TIMESTAMPTZ NOT NULL DEFAULT now(), last_used TIMESTAMPTZ NOT NULL DEFAULT now(), revoked_at TIMESTAMPTZ)`,
      // The app version the device last sent (X-Version); null until a 2.2.0 or newer app is used on it.
      q`ALTER TABLE devices ADD COLUMN IF NOT EXISTS app_version TEXT`,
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
      // Per-user hits of the throttled routes (lib/throttle.ts) in one-hour windows; a user's earlier windows go with the next hit.
      q`CREATE TABLE IF NOT EXISTS rate_hits (
      discord_id TEXT NOT NULL, bucket TEXT NOT NULL, window_start TIMESTAMPTZ NOT NULL,
      hits INTEGER NOT NULL, PRIMARY KEY (discord_id, bucket, window_start))`,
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
      q`CREATE TABLE IF NOT EXISTS notes (
      id SERIAL PRIMARY KEY, kind TEXT NOT NULL CHECK (kind IN ('roadmap', 'murkoff')),
      title TEXT, title_en TEXT, text_tr TEXT NOT NULL DEFAULT '', text_en TEXT,
      state TEXT CHECK (state IN ('planned', 'doing')), who TEXT, source TEXT, date DATE,
      position INTEGER NOT NULL,
      created_at TIMESTAMPTZ NOT NULL DEFAULT now(), updated_at TIMESTAMPTZ NOT NULL DEFAULT now())`,
      // The first roadmap items, once: the id sequence is unused only until the first note, so deleted notes never come back.
      q`INSERT INTO notes (kind, state, title, title_en, text_tr, text_en, position)
      SELECT 'roadmap', r.state, r.title, r.title_en, r.text_tr, r.text_en, r.position
      FROM jsonb_to_recordset(${JSON.stringify(FIRST_ROADMAP.map((item, i) => ({ ...item, position: i + 1 })))}::jsonb)
        AS r(state TEXT, title TEXT, title_en TEXT, text_tr TEXT, text_en TEXT, position INTEGER)
      WHERE NOT (SELECT is_called FROM notes_id_seq)
      ORDER BY r.position`,
      // No allowlist seed: sign-in is open, so seeding `allowed` from the devices would make every account a contributor.
      // The `allowed` rows already there stay (nothing here deletes them).
    ]);
  })().catch((e) => {
    ready = null;
    throw e;
  });
  return ready;
}
