import type { neon } from '@neondatabase/serverless';

export interface Call {
  text: string;
  values: unknown[];
}

export type Handler = (text: string, values: unknown[]) => unknown[] | Promise<unknown[]>;

/** Statement text with whitespace collapsed and each value written as `$`. */
export const textOf = (strings: TemplateStringsArray): string => strings.join('$').replace(/\s+/g, ' ').trim();

/** A stand-in for neon's tagged-template `sql()`: records every statement and answers through `handler`. */
export function fakeSql(handler: Handler): { q: ReturnType<typeof neon>; calls: Call[] } {
  const calls: Call[] = [];
  const q = (strings: TemplateStringsArray, ...values: unknown[]) => {
    const text = textOf(strings);
    calls.push({ text, values });
    return Promise.resolve().then(() => handler(text, values));
  };
  // neon's sql.transaction([...]): the statements were already issued by their tagged calls; the answer is each one's rows.
  q.transaction = (queries: Promise<unknown[]>[]) => Promise.all(queries);
  return { q: q as unknown as ReturnType<typeof neon>, calls };
}
