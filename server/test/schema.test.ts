import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { NOTE_LIMITS } from '../lib/notes.js';
import { textOf } from './fake-sql.js';

vi.mock('@neondatabase/serverless', () => ({ neon: vi.fn() }));

import { neon } from '@neondatabase/serverless';

interface Stmt {
  text: string;
  values: unknown[];
}

/** A cold start: a fresh module instance and one ensureSchema (called twice, the second is a no-op). */
async function coldStart(): Promise<{ list: Stmt[]; transaction: ReturnType<typeof vi.fn> }> {
  vi.resetModules();
  const transaction = vi.fn(async (_list: Stmt[]) => []);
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
    const { list, transaction } = await coldStart();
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
  });

  it('adds app_version to devices right after the devices table', async () => {
    const { list } = await coldStart();
    const at = (start: string) => list.findIndex((s) => s.text.startsWith(start));
    expect(at('ALTER TABLE devices')).toBe(at('CREATE TABLE IF NOT EXISTS devices') + 1);
    expect(list[at('ALTER TABLE devices')].text).toBe('ALTER TABLE devices ADD COLUMN IF NOT EXISTS app_version TEXT');
  });

  it('adds game_pending to users with the other profile columns', async () => {
    const { list } = await coldStart();
    const users = list.find((s) => s.text.startsWith('ALTER TABLE users'))!.text;
    expect(users).toContain('ADD COLUMN IF NOT EXISTS game_pending BOOLEAN NOT NULL DEFAULT false');
  });

  it('puts the first roadmap items in right after the notes table, only while no note was ever stored', async () => {
    const { list } = await coldStart();
    const at = (start: string) => list.findIndex((s) => s.text.startsWith(start));
    expect(at('INSERT INTO notes')).toBe(at('CREATE TABLE IF NOT EXISTS notes') + 1);
    const seed = list[at('INSERT INTO notes')];
    expect(seed.text).toContain('WHERE NOT (SELECT is_called FROM notes_id_seq)');
    const items = JSON.parse(seed.values[0] as string) as Record<string, string | number>[];
    expect(items.map((i) => i.position)).toEqual([1, 2, 3, 4]);
    // Every item has both languages and stays inside the limits a note written in the app has.
    for (const i of items) {
      expect(['planned', 'doing']).toContain(i.state);
      for (const key of ['title', 'title_en', 'text_tr', 'text_en']) {
        const value = i[key] as string;
        expect(value).toBe(value.trim());
        expect(value.length).toBeGreaterThan(0);
        expect(value.length).toBeLessThanOrEqual(key.startsWith('title') ? NOTE_LIMITS.title : NOTE_LIMITS.roadmapText);
      }
    }
  });

  it('seeds no contributor: nothing inserts into allowed or meta, nothing removes an allowed row', async () => {
    for (const env of [undefined, 'production', 'preview']) {
      vi.unstubAllEnvs();
      vi.stubEnv('DATABASE_URL', 'postgres://user@localhost/test');
      if (env) vi.stubEnv('VERCEL_ENV', env);
      const { list } = await coldStart();
      // The table is still created (an existing row keeps the permission); no statement writes to it or to meta.
      expect(list.some((s) => s.text.startsWith('CREATE TABLE IF NOT EXISTS allowed')), String(env)).toBe(true);
      expect(list.filter((s) => /\ballowed\b/.test(s.text) && !s.text.startsWith('CREATE TABLE IF NOT EXISTS allowed')), String(env)).toEqual([]);
      expect(list.filter((s) => /^(INSERT INTO|DELETE FROM|UPDATE|TRUNCATE|DROP)/.test(s.text) && /\b(allowed|meta)\b/.test(s.text)), String(env)).toEqual([]);
    }
  });

  it('an existing allowed row survives re-running the schema', async () => {
    // The model: the rows of `allowed`, changed only by an INSERT or DELETE statement on it.
    const allowed = new Set(['11111']);
    vi.resetModules();
    const transaction = vi.fn(async (list: Stmt[]) => {
      for (const s of list) {
        if (s.text.startsWith('INSERT INTO allowed')) allowed.add('seeded');
        if (/^(DELETE FROM|TRUNCATE|DROP TABLE) allowed/.test(s.text)) allowed.clear();
      }
      return [];
    });
    const q = Object.assign((strings: TemplateStringsArray, ...values: unknown[]) => ({ text: textOf(strings), values }), { transaction });
    vi.mocked(neon).mockReturnValue(q as never);
    for (let i = 0; i < 2; i++) {
      vi.resetModules();
      const db = await import('../lib/db.js');
      await db.ensureSchema();
    }
    expect(transaction).toHaveBeenCalledTimes(2);
    expect([...allowed]).toEqual(['11111']);
  });

  it('creates the rate_hits table right after downloads', async () => {
    const { list } = await coldStart();
    const at = (start: string) => list.findIndex((s) => s.text.startsWith(start));
    expect(at('CREATE TABLE IF NOT EXISTS rate_hits')).toBe(at('CREATE TABLE IF NOT EXISTS downloads') + 1);
    expect(list[at('CREATE TABLE IF NOT EXISTS rate_hits')].text).toBe(
      'CREATE TABLE IF NOT EXISTS rate_hits ( discord_id TEXT NOT NULL, bucket TEXT NOT NULL, window_start TIMESTAMPTZ NOT NULL, ' +
        'hits INTEGER NOT NULL, PRIMARY KEY (discord_id, bucket, window_start))',
    );
  });

  it('creates the notes table after meta', async () => {
    const { list } = await coldStart();
    const at = (start: string) => list.findIndex((s) => s.text.startsWith(start));
    expect(at('CREATE TABLE IF NOT EXISTS notes')).toBe(at('CREATE TABLE IF NOT EXISTS meta') + 1);
    expect(list[at('CREATE TABLE IF NOT EXISTS notes')].text).toBe(
      "CREATE TABLE IF NOT EXISTS notes ( id SERIAL PRIMARY KEY, kind TEXT NOT NULL CHECK (kind IN ('roadmap', 'murkoff')), " +
        "title TEXT, title_en TEXT, text_tr TEXT NOT NULL DEFAULT '', text_en TEXT, " +
        "state TEXT CHECK (state IN ('planned', 'doing')), who TEXT, source TEXT, date DATE, position INTEGER NOT NULL, " +
        'created_at TIMESTAMPTZ NOT NULL DEFAULT now(), updated_at TIMESTAMPTZ NOT NULL DEFAULT now())',
    );
  });
});
