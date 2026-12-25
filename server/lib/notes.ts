import { sql } from './db.js';

export type NoteKind = 'roadmap' | 'murkoff';
export type NoteState = 'planned' | 'doing';

export interface Note {
  id: number;
  kind: NoteKind;
  title: string | null;
  titleEn: string | null;
  text: string;
  textEn: string | null;
  state: NoteState | null;
  who: string | null;
  source: string | null;
  /** `YYYY-MM-DD`. */
  date: string | null;
}

/** Field limits (UTF-16 code units) and the count per kind. */
export const NOTE_LIMITS = { title: 120, roadmapText: 600, murkoffText: 1000, who: 80, source: 200, perKind: 100 } as const;

interface NoteRow {
  id: number;
  kind: NoteKind;
  title: string | null;
  title_en: string | null;
  text_tr: string;
  text_en: string | null;
  state: NoteState | null;
  who: string | null;
  source: string | null;
  date: string | null;
}

const orNull = (v: string | null): string | null => (v === null || v === '' ? null : v);

/** Every note: roadmap first, then murkoff, each by position then id; at most `perKind` of each kind. */
export async function listNotes(): Promise<Note[]> {
  const rows = (await sql()`SELECT id, kind, title, title_en, text_tr, text_en, state, who, source, to_char(date, 'YYYY-MM-DD') AS date
    FROM (SELECT *, row_number() OVER (PARTITION BY kind ORDER BY position, id) AS n FROM notes) x
    WHERE n <= 100
    ORDER BY CASE kind WHEN 'roadmap' THEN 0 ELSE 1 END, position, id`) as NoteRow[];
  return rows.map((r) => ({
    id: Number(r.id),
    kind: r.kind,
    title: orNull(r.title),
    titleEn: orNull(r.title_en),
    text: r.text_tr,
    textEn: orNull(r.text_en),
    state: r.state,
    who: r.who,
    source: r.source,
    date: r.date,
  }));
}
