import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { textOf } from './fake-sql.js';

vi.mock('@neondatabase/serverless', () => ({ neon: vi.fn() }));

import { neon } from '@neondatabase/serverless';

interface Stmt {
  text: string;
  values: unknown[];
}

/** A tiny model of the tables the seed touches, driven by the statement texts of one transaction. */
interface World {
  devices: { discord_id: string; revoked: boolean }[];
  allowed: Set<string>;
  meta: Map<string, string>;
}

function apply(world: World, list: Stmt[]): void {
  for (const s of list) {
    if (s.text.startsWith('INSERT INTO allowed')) {
      if (!world.meta.has(s.values[0] as string)) for (const d of world.devices) if (!d.revoked) world.allowed.add(d.discord_id);
    } else if (s.text.startsWith('INSERT INTO meta')) {
      if (!world.meta.has(s.values[0] as string)) world.meta.set(s.values[0] as string, 'now');
    }
  }
}

/** A cold start: a fresh module instance, one ensureSchema, its transaction applied to the world. */
async function coldStart(world: World): Promise<{ list: Stmt[]; transaction: ReturnType<typeof vi.fn> }> {
  vi.resetModules();
  const transaction = vi.fn(async (list: Stmt[]) => {
    apply(world, list);
    return [];
  });
  const q = Object.assign((strings: TemplateStringsArray, ...values: unknown[]) => ({ text: textOf(strings), values }), { transaction });
  vi.mocked(neon).mockReturnValue(q as never);
  const db = await import('../lib/db.js');
  await db.ensureSchema();
  await db.ensureSchema();
  return { list: transaction.mock.calls[0][0] as Stmt[], transaction };
}

beforeEach(() => vi.stubEnv('DATABASE_URL', 'postgres://user@localhost/test'));
afterEach(() => vi.unstubAllEnvs());

describe('ensureSchema', () => {
  it('adds votes, allowed and meta inside the advisory-locked transaction', async () => {
    const world: World = { devices: [], allowed: new Set(), meta: new Map() };
    const { list, transaction } = await coldStart(world);
    expect(transaction).toHaveBeenCalledTimes(1);
    expect(list[0].text).toBe('SELECT pg_advisory_xact_lock(727274)');
    const at = (start: string) => list.findIndex((s) => s.text.startsWith(start));
    const votes = list[at('CREATE TABLE IF NOT EXISTS votes')].text;
    expect(votes).toContain('vote SMALLINT NOT NULL CHECK (vote IN (-1, 1))');
    expect(votes).toContain('at TIMESTAMPTZ NOT NULL DEFAULT now()');
    expect(votes).toContain('PRIMARY KEY (discord_id, trial, seed)');
    expect(list[at('CREATE TABLE IF NOT EXISTS allowed')].text).toContain('discord_id TEXT PRIMARY KEY, added_at TIMESTAMPTZ NOT NULL DEFAULT now()');
    expect(list[at('CREATE TABLE IF NOT EXISTS meta')].text).toContain('key TEXT PRIMARY KEY, value TEXT NOT NULL');
    expect(list[at('CREATE TABLE IF NOT EXISTS vote_posts')].text).toContain('PRIMARY KEY (discord_id, trial, seed, code)');
    // The Outlast profile columns, added to an existing users table right after it is created.
    const profile = list[at('ALTER TABLE users')].text;
    expect(at('ALTER TABLE users')).toBe(at('CREATE TABLE IF NOT EXISTS users') + 1);
    for (const column of [
      'profile_url TEXT',
      'profile_locked BOOLEAN NOT NULL DEFAULT false',
      'game_name TEXT',
      'game_icon SMALLINT',
      'game_prestige SMALLINT',
      'game_level SMALLINT',
      'game_checked_at TIMESTAMPTZ',
    ]) {
      expect(profile).toContain(`ADD COLUMN IF NOT EXISTS ${column}`);
    }

    const seed = list[at('INSERT INTO allowed')];
    const mark = list[at('INSERT INTO meta')];
    expect(seed.text).toContain('SELECT DISTINCT discord_id FROM devices');
    expect(seed.text).toContain('WHERE revoked_at IS NULL AND NOT EXISTS (SELECT 1 FROM meta WHERE key = $)');
    expect(seed.values).toEqual(['allowlist_seeded']);
    expect(mark.text).toContain('ON CONFLICT (key) DO NOTHING');
    expect(mark.values).toEqual(['allowlist_seeded']);
    // Tables first, then the seed, then its marker.
    expect(at('CREATE TABLE IF NOT EXISTS meta')).toBeLessThan(at('INSERT INTO allowed'));
    expect(at('INSERT INTO allowed')).toBeLessThan(at('INSERT INTO meta'));
  });

  it('seeds the active devices once; later cold starts leave the list alone', async () => {
    const world: World = {
      devices: [
        { discord_id: '11111', revoked: false },
        { discord_id: '11111', revoked: false },
        { discord_id: '22222', revoked: true },
        { discord_id: '33333', revoked: false },
      ],
      allowed: new Set(),
      meta: new Map(),
    };
    await coldStart(world);
    expect([...world.allowed].sort()).toEqual(['11111', '33333']);
    expect(world.meta.has('allowlist_seeded')).toBe(true);

    // The owner takes 33333 away and a new device signs in; the next cold start must not re-add either.
    world.allowed.delete('33333');
    world.devices.push({ discord_id: '44444', revoked: false });
    await coldStart(world);
    expect([...world.allowed].sort()).toEqual(['11111']);
  });

  it('a preview deployment writes neither the seed nor its marker', async () => {
    vi.stubEnv('VERCEL_ENV', 'preview');
    const world: World = { devices: [{ discord_id: '11111', revoked: false }], allowed: new Set(), meta: new Map() };
    const { list } = await coldStart(world);
    expect(list.some((s) => s.text.startsWith('INSERT INTO allowed'))).toBe(false);
    expect(list.some((s) => s.text.startsWith('INSERT INTO meta'))).toBe(false);
    expect(list.some((s) => s.text.startsWith('CREATE TABLE IF NOT EXISTS allowed'))).toBe(true);
    expect(world.allowed.size).toBe(0);
    expect(world.meta.size).toBe(0);

    // Production (and a local run without VERCEL_ENV) seeds as before.
    vi.stubEnv('VERCEL_ENV', 'production');
    await coldStart(world);
    expect([...world.allowed]).toEqual(['11111']);
  });
});
