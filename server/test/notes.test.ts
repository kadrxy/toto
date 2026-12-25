import { beforeEach, describe, expect, it, vi } from 'vitest';
import { fakeSql } from './fake-sql.js';

vi.mock('../lib/db.js', () => ({ OWNER_ID_KEY: 'owner_id', ensureSchema: vi.fn(async () => {}), sql: vi.fn() }));
vi.mock('../lib/auth.js', () => ({ authenticate: vi.fn() }));
vi.mock('../lib/discord.js', () => ({ knownOwner: vi.fn(() => null), ownerId: vi.fn(async () => null), post: vi.fn(async () => {}) }));

import { GET } from '../api/codes.js';
import type { AuthUser } from '../lib/auth.js';
import { authenticate } from '../lib/auth.js';
import { sql } from '../lib/db.js';
import { NOTE_LIMITS } from '../lib/notes.js';

const get = (query = '') => GET(new Request(`https://x.test/api/codes${query}`));
const signedIn = () => vi.mocked(authenticate).mockResolvedValue({ ok: true, user: { id: '123456789012345678', name: 'n', allowed: true } as AuthUser });
const notesRow = (over: Record<string, unknown>) => ({
  id: 1, kind: 'roadmap', title: 'T', title_en: null, text_tr: '', text_en: null, state: 'planned', who: null, source: null, date: null, ...over,
});

let rows: unknown[];
let calls: { text: string; values: unknown[] }[];
const isNotes = (t: string) => t.includes('FROM (SELECT *, row_number() OVER');

beforeEach(() => {
  vi.resetAllMocks();
  rows = [];
  const fake = fakeSql((text) => (isNotes(text) ? rows : []));
  calls = fake.calls;
  vi.mocked(sql).mockReturnValue(fake.q);
  signedIn();
});

describe('GET /api/codes?op=notes', () => {
  it('any signed-in user reads the notes: roadmap first, then by position and id', async () => {
    rows = [
      notesRow({ id: 2, title: 'A', title_en: 'A en', text_tr: 'metin', text_en: 'text', state: 'doing' }),
      notesRow({ id: 5, kind: 'murkoff', title: null, state: null, text_tr: 'a\nb', who: 'Biri', source: 'x', date: '2026-12-01' }),
    ];
    const res = await get('?op=notes');
    expect(res.status).toBe(200);
    expect(await res.json()).toEqual({
      ok: true,
      notes: [
        { id: 2, kind: 'roadmap', title: 'A', titleEn: 'A en', text: 'metin', textEn: 'text', state: 'doing', who: null, source: null, date: null },
        { id: 5, kind: 'murkoff', title: null, titleEn: null, text: 'a\nb', textEn: null, state: null, who: 'Biri', source: 'x', date: '2026-12-01' },
      ],
    });
    const text = calls.find((c) => isNotes(c.text))!.text;
    expect(text).toContain("ORDER BY CASE kind WHEN 'roadmap' THEN 0 ELSE 1 END, position, id");
    expect(Object.keys(((await (await get('?op=notes')).json()) as { notes: object[] }).notes[0])).toEqual([
      'id', 'kind', 'title', 'titleEn', 'text', 'textEn', 'state', 'who', 'source', 'date',
    ]);
  });

  it('a date is YYYY-MM-DD text and an empty English text is null', async () => {
    rows = [notesRow({ kind: 'murkoff', title_en: '', text_en: '', date: '2026-12-01' })];
    const body = (await (await get('?op=notes')).json()) as { notes: { titleEn: unknown; textEn: unknown; date: unknown }[] };
    expect(calls.find((c) => isNotes(c.text))!.text).toContain("to_char(date, 'YYYY-MM-DD') AS date");
    expect(body.notes[0]).toMatchObject({ titleEn: null, textEn: null, date: '2026-12-01' });
  });

  it('each kind is capped at 100 in the statement', async () => {
    await get('?op=notes');
    const text = calls.find((c) => isNotes(c.text))!.text;
    expect(NOTE_LIMITS.perKind).toBe(100);
    expect(text).toContain('row_number() OVER (PARTITION BY kind ORDER BY position, id)');
    expect(text).toContain('n <= 100');
  });

  it('no notes yet: an empty list', async () => {
    expect(await (await get('?op=notes')).json()).toEqual({ ok: true, notes: [] });
  });

  it('signed out: the 401 passes through', async () => {
    vi.mocked(authenticate).mockResolvedValue({ ok: false, response: new Response('{"ok":false,"reason":"signed-out"}', { status: 401 }) });
    const res = await get('?op=notes');
    expect(res.status).toBe(401);
    expect(await res.json()).toEqual({ ok: false, reason: 'signed-out' });
    expect(calls).toHaveLength(0);
  });

  it('an unknown op is 400 invalid; plain GET /api/codes is unchanged', async () => {
    for (const q of ['?op=other', '?op=', '?op=Notes']) {
      const res = await get(q);
      expect(res.status).toBe(400);
      expect(await res.json()).toEqual({ ok: false, reason: 'invalid' });
    }
    const plain = (await (await get()).json()) as Record<string, unknown>;
    expect(Object.keys(plain)).toEqual(['version', 'entries', 'contributors']);
    expect(calls.some((c) => isNotes(c.text))).toBe(false);
  });
});
