import { readFileSync, readdirSync } from 'node:fs';
import { join, relative, sep } from 'node:path';
import { expect, it } from 'vitest';

const walk = (dir: string): string[] =>
  readdirSync(dir, { withFileTypes: true }).flatMap((e) => (e.isDirectory() ? walk(join(dir, e.name)) : e.name.endsWith('.ts') ? [join(dir, e.name)] : []));

const API = new URL('../api', import.meta.url).pathname.replace(/^\/([A-Za-z]:)/, '$1');
/** The function files, relative to api/ with forward slashes. */
const files = walk(API).map((f) => relative(API, f).split(sep).join('/'));

// Vercel Hobby limit of 12 functions per deployment: every .ts file under api/ is one function.
it('api/ holds at most 12 function files', () => {
  expect(files.length).toBeLessThanOrEqual(12);
});

// start, go, poll and callback are one dynamic route; their paths (and the Discord redirect URI) stay as they were.
it('the nine public functions exist; the four login routes are one', () => {
  for (const f of ['codes.ts', 'contribute.ts', 'download.ts', 'health.ts', 'interactions.ts', 'session.ts', 'update.ts', 'dl/[ticket].ts', 'login/[step].ts']) {
    expect(files).toContain(f);
  }
  expect(files.filter((f) => f.startsWith('login/'))).toEqual(['login/[step].ts']);
});

// The app's Veriler page opens <server>/contact (the browser may open only the server's host): a temporary redirect,
// not a function, to the owner's Discord profile.
it('/contact redirects to the Discord profile of the owner', () => {
  const config = JSON.parse(readFileSync(new URL('../vercel.json', import.meta.url), 'utf8'));
  expect(config.redirects).toEqual([
    { source: '/contact', destination: 'https://discord.com/users/516486926551744529', permanent: false },
  ]);
});
