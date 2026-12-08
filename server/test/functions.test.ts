import { readFileSync, readdirSync } from 'node:fs';
import { join } from 'node:path';
import { expect, it } from 'vitest';

const walk = (dir: string): string[] =>
  readdirSync(dir, { withFileTypes: true }).flatMap((e) => (e.isDirectory() ? walk(join(dir, e.name)) : e.name.endsWith('.ts') ? [join(dir, e.name)] : []));

// Vercel Hobby limit of 12 functions per deployment: every .ts file under api/ is one function.
it('api/ holds at most 12 function files', () => {
  expect(walk(new URL('../api', import.meta.url).pathname.replace(/^\/([A-Za-z]:)/, '$1'))).length.lessThanOrEqual(12);
});

// The app's Veriler page opens <server>/contact (the browser may open only the server's host): a temporary redirect,
// not a function, to the owner's Discord profile.
it('/contact redirects to the Discord profile of the owner', () => {
  const config = JSON.parse(readFileSync(new URL('../vercel.json', import.meta.url), 'utf8'));
  expect(config.redirects).toEqual([
    { source: '/contact', destination: 'https://discord.com/users/516486926551744529', permanent: false },
  ]);
});
