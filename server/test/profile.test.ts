import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { fakeSql } from './fake-sql.js';

vi.mock('../lib/db.js', () => ({ ensureSchema: vi.fn(async () => {}), sql: vi.fn() }));
vi.mock('../lib/auth.js', () => ({ authenticate: vi.fn() }));
vi.mock('../lib/github.js', () => ({ latestRelease: vi.fn(async () => null) }));
vi.mock('../lib/store.js', () => ({ communityFor: vi.fn(async () => ({ version: 'abcdefabcdef', entries: [], contributors: [] })) }));
vi.mock('@vercel/functions', () => ({ waitUntil: vi.fn() }));

import { waitUntil } from '@vercel/functions';
import { GET as sessionGET } from '../api/session.js';
import { authenticate } from '../lib/auth.js';
import { sql } from '../lib/db.js';
import {
  decodeEntities,
  fetchPreview,
  isProfileUrl,
  lockProfile,
  noteProfile,
  parsePreview,
  parseProfileLink,
  profileUrlFromHeader,
  refreshProfile,
} from '../lib/profile.js';

const GUID = '0f8fad5b-d9cb-469f-a165-70867728950e';
const PAGE = `https://outlasttrialsstats.com/profile/${GUID}`;
const SLUG_PAGE = 'https://outlasttrialsstats.com/@Kadrxy';
const ME = '123456789012345678';

// Hand-written pages in the formats the site serves (head only; the rest of a page does not matter).
const page = (head: string) => `<!DOCTYPE html><html lang="en"><head><meta charSet="utf-8"/>${head}</head><body><div id="app"></div></body></html>`;
const KADRXY = page(
  '<title>Kadrxy 620km/h - The Outlast Trials Stats</title>' +
    '<meta property="og:title" content="Kadrxy 620km/h - The Outlast Trials Stats"/>' +
    '<meta property="og:description" content="Kadrxy 620km/h &#x2014; Steam &middot; Prestige 12 &middot; Level 45. View full stats, recent trials, and badges on The Outlast Trials Stats."/>' +
    '<meta property="og:image" content="https://outlasttrialsstats.com/game-assets/player_icon_38.webp"/>' +
    '<meta name="twitter:card" content="summary"/>',
);
const REORDERED = page(
  "<meta content='Ali &amp; Veli - The Outlast Trials Stats' property='og:title'>" +
    '<meta\n  content="Ali &amp; Veli — PlayStation · Level 7. View full stats, recent trials, and badges on The Outlast Trials Stats."\n  name="og:description" >' +
    '<META CONTENT="https://outlasttrialsstats.com/game-assets/player_icon_05.webp" PROPERTY="OG:IMAGE">',
);

describe('profile links', () => {
  it('X-Profile: a lowercase GUID with dashes only', () => {
    expect(profileUrlFromHeader(GUID)).toBe(PAGE);
    for (const v of [null, '', GUID.toUpperCase(), `{${GUID}}`, GUID.replace(/-/g, ''), `${GUID} `, `${GUID}/x`, '../../etc']) {
      expect(profileUrlFromHeader(v), String(v)).toBeNull();
    }
  });
  it('owner links: /@slug or /profile/guid, normalised, nothing else', () => {
    expect(parseProfileLink('https://outlasttrialsstats.com/@Kadrxy')).toBe(SLUG_PAGE);
    expect(parseProfileLink('https://outlasttrialsstats.com/@Kadrxy/')).toBe(SLUG_PAGE);
    expect(parseProfileLink(' https://outlasttrialsstats.com/@a.b_c-9 ')).toBe('https://outlasttrialsstats.com/@a.b_c-9');
    expect(parseProfileLink(`https://outlasttrialsstats.com/profile/${GUID.toUpperCase()}/`)).toBe(PAGE);
    for (const v of [
      'https://outlasttrialsstats.com/@Kadrxy?x=1',
      'https://outlasttrialsstats.com/@Kadrxy#top',
      'http://outlasttrialsstats.com/@Kadrxy',
      'https://www.outlasttrialsstats.com/@Kadrxy',
      'https://outlasttrialsstats.com.evil.example/@Kadrxy',
      'https://user@outlasttrialsstats.com/@Kadrxy',
      'https://outlasttrialsstats.com:8443/@Kadrxy',
      'https://outlasttrialsstats.com/@Kad rxy',
      'https://outlasttrialsstats.com/@Kadrxy//',
      `https://outlasttrialsstats.com/@${'a'.repeat(65)}`,
      'https://outlasttrialsstats.com/@',
      'https://outlasttrialsstats.com/profile/not-a-guid',
      'https://outlasttrialsstats.com/leaderboard',
      'outlasttrialsstats.com/@Kadrxy',
      5,
      null,
    ]) {
      expect(parseProfileLink(v), String(v)).toBeNull();
    }
    expect(isProfileUrl(SLUG_PAGE)).toBe(true);
    expect(isProfileUrl(`${SLUG_PAGE}/`)).toBe(false);
    expect(isProfileUrl(`https://outlasttrialsstats.com/profile/${GUID.toUpperCase()}`)).toBe(false);
  });
});

describe('preview parsing', () => {
  it('the real formats: name, prestige, level, icon', () => {
    expect(parsePreview(KADRXY)).toEqual({ name: 'Kadrxy 620km/h', icon: 38, prestige: 12, level: 45 });
  });
  it('attribute order, quotes, case, name= and entities vary', () => {
    expect(parsePreview(REORDERED)).toEqual({ name: 'Ali & Veli', icon: 5, prestige: null, level: 7 });
  });
  it('an icon that is not exactly a two-digit player_icon webp on the site is no icon', () => {
    for (const image of [
      'https://outlasttrialsstats.com/game-assets/player_icon_7.webp',
      'https://outlasttrialsstats.com/game-assets/player_icon_100.webp',
      'https://outlasttrialsstats.com/game-assets/player_icon_38.png',
      'https://evil.example/game-assets/player_icon_38.webp',
      'https://outlasttrialsstats.com/game-assets/player_icon_38.webp?v=2',
      '',
    ]) {
      const html = page(`<meta property="og:title" content="A - The Outlast Trials Stats"><meta property="og:image" content="${image}">`);
      expect(parsePreview(html)?.icon, image).toBeNull();
    }
  });
  it('numbers outside 0..999 and numbers inside the name are not read', () => {
    const html = page(
      '<meta property="og:title" content="Level 5 Guy - The Outlast Trials Stats">' +
        '<meta property="og:description" content="Level 5 Guy — Steam · Prestige 1000 · Level 0. View full stats.">',
    );
    expect(parsePreview(html)).toEqual({ name: 'Level 5 Guy', icon: null, prestige: null, level: 0 });
  });
  it('the name is cleaned and cut to 32; an empty name keeps the Discord name (null)', () => {
    const long = page(`<meta property="og:title" content="A&#x202E;B&#8203;${'x'.repeat(40)} - The Outlast Trials Stats">`);
    expect(parsePreview(long)?.name).toBe(`AB${'x'.repeat(30)}`);
    const empty = page('<meta property="og:title" content="&#x200B; - The Outlast Trials Stats">');
    expect(parsePreview(empty)).toEqual({ name: null, icon: null, prestige: null, level: null });
  });
  it('the last suffix ends the name; a page without it is not a profile page', () => {
    expect(parsePreview(page('<meta property="og:title" content="A - The Outlast Trials Stats - The Outlast Trials Stats">'))?.name).toBe(
      'A - The Outlast Trials Stats',
    );
    expect(parsePreview(page('<meta property="og:title" content="The Outlast Trials Stats">'))).toBeNull();
    expect(parsePreview(page('<title>Kadrxy - The Outlast Trials Stats</title>'))).toBeNull();
    expect(parsePreview('')).toBeNull();
  });
  it('only the head is read; a tag body over 2048 characters is skipped', () => {
    const title = '<meta property="og:title" content="A - The Outlast Trials Stats">';
    expect(parsePreview(`<html><head></head><body>${title}</body></html>`)).toBeNull();
    expect(parsePreview(`<html><HEAD></HEAD >${title}`)).toBeNull();
    expect(parsePreview(`<html><head>${title}</head><body><meta property="og:image" content="https://outlasttrialsstats.com/game-assets/player_icon_01.webp"></body>`)?.icon).toBeNull();
    // </header> is not the end of the head.
    expect(parsePreview(`<head><header></header>${title}</head>`)?.name).toBe('A');
    const long = `<meta property="og:title" content="${'x'.repeat(2048)} - The Outlast Trials Stats">`;
    expect(parsePreview(page(long))).toBeNull();
    expect(parsePreview(page(`${long}${title}`))?.name).toBe('A');
  });
  it('attributes: self-closing, unquoted, spaced, an unclosed quote, a look-alike name', () => {
    expect(parsePreview(page('<meta property=og:title content="A - The Outlast Trials Stats"/>'))?.name).toBe('A');
    expect(parsePreview(page('<meta property = "og:title"\tcontent = \'B - The Outlast Trials Stats\' / >'))?.name).toBe('B');
    expect(parsePreview(page('<meta data-name="og:title" content="C - The Outlast Trials Stats">'))).toBeNull();
    // An unclosed quote runs to the end of the tag.
    expect(parsePreview(page('<meta content="D - The Outlast Trials Stats" property="og:title>'))?.name).toBe('D');
    expect(parsePreview(page('<meta content="E - The Outlast Trials Stats property="og:title">'))).toBeNull();
    expect(parsePreview(page('<meta property="og:title" property="og:image" content="F - The Outlast Trials Stats">'))?.name).toBe('F');
  });
  it('hostile pages of 512 KiB parse in linear time', () => {
    const size = 512 * 1024;
    const fill = (unit: string) => unit.repeat(Math.ceil(size / unit.length)).slice(0, size);
    for (const hostile of [
      fill('<meta '),
      fill('<meta content="'),
      `<meta ${fill('a')}>`,
      fill(`<meta ${'a'.repeat(2040)}>`),
      fill(`<meta ${'a='.repeat(1000)}>`),
      fill('<meta property="og:title" content=\'x - The Outlast Trials Stats'),
      fill('&#x2014;'),
      fill(`${'<meta '.repeat(300)}>`),
    ]) {
      const t = performance.now();
      parsePreview(hostile);
      expect(performance.now() - t, hostile.slice(0, 30)).toBeLessThan(250);
    }
  });
  it('entities', () => {
    expect(decodeEntities('a &amp; b &lt;c&gt; &quot;d&quot; &#39;e&#39; &#x2014; &mdash; &bogus; &#0; &#xD800;')).toBe(
      'a & b <c> "d" \'e\' — — &bogus;  ',
    );
  });
});

describe('preview fetch', () => {
  afterEach(() => vi.unstubAllGlobals());
  const html = (body: string, status = 200, headers: Record<string, string> = {}) => new Response(body, { status, headers });

  it('GETs the page without auth, follows no redirect by itself, and parses it', async () => {
    const f = vi.fn(async () => html(KADRXY));
    vi.stubGlobal('fetch', f);
    expect(await fetchPreview(PAGE)).toEqual({ name: 'Kadrxy 620km/h', icon: 38, prestige: 12, level: 45 });
    const [url, init] = f.mock.calls[0] as unknown as [string, RequestInit];
    expect(url).toBe(PAGE);
    expect(init.redirect).toBe('manual');
    const h = new Headers(init.headers);
    expect(h.has('authorization')).toBe(false);
    expect(h.has('cookie')).toBe(false);
    expect(h.get('user-agent')).toBe('Mozilla/5.0 (compatible; TrialsOverlay)');
  });
  it('a redirect to another stats page is followed; one elsewhere is not', async () => {
    const f = vi.fn(async (url: string | URL) =>
      String(url) === PAGE ? html('', 308, { location: '/@Kadrxy' }) : html(KADRXY),
    );
    vi.stubGlobal('fetch', f);
    expect((await fetchPreview(PAGE))?.name).toBe('Kadrxy 620km/h');
    expect(f.mock.calls.map((c) => String(c[0]))).toEqual([PAGE, SLUG_PAGE]);

    const g = vi.fn(async () => html('', 302, { location: 'https://evil.example/@Kadrxy' }));
    vi.stubGlobal('fetch', g);
    expect(await fetchPreview(PAGE)).toBeNull();
    expect(g).toHaveBeenCalledTimes(1);

    const loop = vi.fn(async () => html('', 301, { location: SLUG_PAGE }));
    vi.stubGlobal('fetch', loop);
    expect(await fetchPreview(SLUG_PAGE)).toBeNull();
    expect(loop).toHaveBeenCalledTimes(3);
  });
  it('failures are null', async () => {
    vi.stubGlobal('fetch', vi.fn(async () => html('nope', 404)));
    expect(await fetchPreview(PAGE)).toBeNull();
    vi.stubGlobal('fetch', vi.fn(async () => html('<html></html>')));
    expect(await fetchPreview(PAGE)).toBeNull();
    vi.stubGlobal('fetch', vi.fn(async () => Promise.reject(new Error('timeout'))));
    expect(await fetchPreview(PAGE)).toBeNull();
  });
  it('only allowed urls are fetched', async () => {
    const f = vi.fn(async () => html(KADRXY));
    vi.stubGlobal('fetch', f);
    for (const u of ['https://evil.example/@x', `${SLUG_PAGE}/`, `${SLUG_PAGE}?a=1`]) expect(await fetchPreview(u)).toBeNull();
    expect(f).not.toHaveBeenCalled();
  });
  it('reads at most 512 KiB', async () => {
    const pad = 'x'.repeat(600 * 1024);
    vi.stubGlobal('fetch', vi.fn(async () => html(`<html><head>${pad}${KADRXY}`)));
    expect(await fetchPreview(PAGE)).toBeNull();
    vi.stubGlobal('fetch', vi.fn(async () => html(`${KADRXY}${pad}`)));
    expect((await fetchPreview(PAGE))?.level).toBe(45);
  });
  it('stops reading at </head>, also when it is split across chunks', async () => {
    const enc = new TextEncoder();
    const head = KADRXY.slice(0, KADRXY.indexOf('</head>') + 3);
    const rest = KADRXY.slice(head.length);
    let pulls = 0;
    let cancelled = false;
    const body = new ReadableStream<Uint8Array>({
      pull(c) {
        pulls++;
        if (pulls === 1) c.enqueue(enc.encode(head));
        else if (pulls === 2) c.enqueue(enc.encode(rest));
        else c.enqueue(enc.encode('x'.repeat(64 * 1024)));
      },
      cancel() {
        cancelled = true;
      },
    });
    vi.stubGlobal('fetch', vi.fn(async () => new Response(body)));
    expect((await fetchPreview(PAGE))?.name).toBe('Kadrxy 620km/h');
    expect(cancelled).toBe(true);
    expect(pulls).toBeLessThanOrEqual(3);
  });
  /** A body sent in chunks of `step` bytes. */
  const chunked = (text: string, step: number) => {
    const bytes = new TextEncoder().encode(text);
    let at = 0;
    return new ReadableStream<Uint8Array>({
      pull(c) {
        if (at >= bytes.length) c.close();
        else c.enqueue(bytes.subarray(at, (at += step)));
      },
    });
  };
  it('</head> split at any byte, after multi-byte text', async () => {
    const withUnicode = KADRXY.replace('<head>', '<head><title>Çağrı — ü</title>');
    for (let step = 1; step <= 12; step++) {
      vi.stubGlobal('fetch', vi.fn(async () => new Response(chunked(withUnicode, step))));
      expect(await fetchPreview(PAGE), `step ${step}`).toEqual({ name: 'Kadrxy 620km/h', icon: 38, prestige: 12, level: 45 });
    }
  });
  it('many one-byte chunks stay linear', async () => {
    // 240 KB one byte at a time: about half a second when linear, several seconds when each chunk rescans the text so far.
    vi.stubGlobal('fetch', vi.fn(async () => new Response(chunked(`<html><head>${'<meta '.repeat(40000)}`, 1))));
    const t = performance.now();
    expect(await fetchPreview(PAGE)).toBeNull();
    expect(performance.now() - t).toBeLessThan(4000);
  });
});

// ---------------------------------------------------------------------------------------- stored profile

interface Row {
  name: string;
  profile_url: string | null;
  profile_locked: boolean;
  game_name: string | null;
  game_icon: number | null;
  game_prestige: number | null;
  game_level: number | null;
  /** Minutes since the last preview check; null: never checked, or the page changed (due). */
  checked: number | null;
}
let users: Map<string, Row>;
const DAY = 24 * 60;
const CARD_CLEARED = { game_name: null, game_icon: null, game_prestige: null, game_level: null };

const row = (over: Partial<Row> = {}): Row => ({
  name: 'Ben',
  profile_url: null,
  profile_locked: false,
  game_name: null,
  game_icon: null,
  game_prestige: null,
  game_level: null,
  checked: null,
  ...over,
});

// The model applies a clause only when the statement carries it, so a test fails when a clause goes missing.
const has = (text: string, part: string) => text.includes(part);
const HEADER_CLEARS = 'game_checked_at = NULL, game_name = NULL, game_icon = NULL, game_prestige = NULL, game_level = NULL';
const HEADER_COOLDOWN = "AND (game_checked_at IS NULL OR game_checked_at < now() - interval '10 minutes')";
const LOCK_CLEARS = [
  'game_name = CASE WHEN users.profile_url IS DISTINCT FROM EXCLUDED.profile_url THEN NULL ELSE users.game_name END',
  'game_icon = CASE WHEN users.profile_url IS DISTINCT FROM EXCLUDED.profile_url THEN NULL ELSE users.game_icon END',
  'game_prestige = CASE WHEN users.profile_url IS DISTINCT FROM EXCLUDED.profile_url THEN NULL ELSE users.game_prestige END',
  'game_level = CASE WHEN users.profile_url IS DISTINCT FROM EXCLUDED.profile_url THEN NULL ELSE users.game_level END',
];

beforeEach(() => {
  users = new Map([[ME, row()]]);
  const fake = fakeSql((text, v) => {
    if (text.startsWith('UPDATE users SET profile_url = $, game_checked_at = NULL')) {
      const [url, id, same] = v as string[];
      const u = users.get(id);
      const cooling = has(text, HEADER_COOLDOWN) && u?.checked !== null && u!.checked < 10;
      if (u && !u.profile_locked && u.profile_url !== same && !cooling) {
        Object.assign(u, { profile_url: url, checked: null }, has(text, HEADER_CLEARS) ? CARD_CLEARED : {});
      }
      return [];
    }
    if (text.startsWith('UPDATE users SET game_checked_at = now()')) {
      expect(text).toContain("AND (game_checked_at IS NULL OR game_checked_at < now() - interval '24 hours')");
      const u = users.get(v[0] as string);
      if (!u || u.profile_url === null || (u.checked !== null && u.checked < DAY)) return [];
      u.checked = 0;
      return [{ profile_url: u.profile_url }];
    }
    if (text.startsWith('UPDATE users SET game_name = $')) {
      const [game_name, game_icon, game_prestige, game_level, id, url] = v as [string, number, number, number, string, string];
      const u = users.get(id);
      if (u && u.profile_url === url) Object.assign(u, { game_name, game_icon, game_prestige, game_level });
      return [];
    }
    if (text.startsWith('INSERT INTO users (discord_id, name, profile_url, profile_locked)')) {
      const [id, name, url] = v as string[];
      const u = users.get(id);
      const clears = LOCK_CLEARS.every((part) => has(text, part)) && u?.profile_url !== url;
      if (u) Object.assign(u, { profile_url: url, profile_locked: true, checked: null }, clears ? CARD_CLEARED : {});
      else users.set(id, row({ name, profile_url: url, profile_locked: true }));
      return [];
    }
    throw new Error(`unexpected SQL: ${text}`);
  });
  vi.mocked(sql).mockReturnValue(fake.q);
});
afterEach(() => vi.unstubAllGlobals());

describe('stored profile', () => {
  it('an X-Profile GUID sets the page and the preview is read and stored', async () => {
    const f = vi.fn(async () => new Response(KADRXY));
    vi.stubGlobal('fetch', f);
    await noteProfile(ME, GUID);
    expect(users.get(ME)).toMatchObject({ profile_url: PAGE, game_name: 'Kadrxy 620km/h', game_icon: 38, game_prestige: 12, game_level: 45, checked: 0 });
    expect(f).toHaveBeenCalledTimes(1);
    // Fresh: the next check within 24 h fetches nothing.
    await noteProfile(ME, GUID);
    expect(f).toHaveBeenCalledTimes(1);
  });
  it('a stale preview is read again; a failure keeps the stored one and still counts as checked', async () => {
    users.set(ME, row({ profile_url: PAGE, game_name: 'Old', game_icon: 1, checked: DAY + 60 }));
    vi.stubGlobal('fetch', vi.fn(async () => new Response('down', { status: 503 })));
    await noteProfile(ME, null);
    expect(users.get(ME)).toMatchObject({ game_name: 'Old', game_icon: 1, checked: 0 });
  });
  it('a locked page is not replaced by the header', async () => {
    users.set(ME, row({ profile_url: SLUG_PAGE, profile_locked: true, checked: 0 }));
    const f = vi.fn(async () => new Response(KADRXY));
    vi.stubGlobal('fetch', f);
    await noteProfile(ME, GUID);
    expect(users.get(ME)!.profile_url).toBe(SLUG_PAGE);
    expect(f).not.toHaveBeenCalled();
  });
  it('an invalid header changes nothing; no page means no fetch', async () => {
    const f = vi.fn(async () => new Response(KADRXY));
    vi.stubGlobal('fetch', f);
    await noteProfile(ME, GUID.toUpperCase());
    expect(users.get(ME)!.profile_url).toBeNull();
    expect(f).not.toHaveBeenCalled();
  });
  it('the owner lock sets the page for a known or a new user and makes it due', async () => {
    users.set(ME, row({ profile_url: PAGE, checked: 0 }));
    await lockProfile(ME, SLUG_PAGE, 'ignored');
    expect(users.get(ME)).toMatchObject({ name: 'Ben', profile_url: SLUG_PAGE, profile_locked: true, checked: null });
    await lockProfile('223456789012345678', SLUG_PAGE, 'Veli');
    expect(users.get('223456789012345678')).toMatchObject({ name: 'Veli', profile_url: SLUG_PAGE, profile_locked: true });
    vi.stubGlobal('fetch', vi.fn(async () => new Response(REORDERED)));
    await refreshProfile(ME);
    expect(users.get(ME)).toMatchObject({ game_name: 'Ali & Veli', game_icon: 5, game_prestige: null, game_level: 7 });
  });
  it('another page clears the old card, so an unreadable new page shows the Discord name', async () => {
    const old = { game_name: 'Wrong Person', game_icon: 9, game_prestige: 3, game_level: 30 };
    vi.stubGlobal('fetch', vi.fn(async () => new Response('missing', { status: 404 })));
    // The owner's lock to another page.
    users.set(ME, row({ profile_url: PAGE, profile_locked: true, checked: 0, ...old }));
    await lockProfile(ME, SLUG_PAGE, 'ignored');
    await refreshProfile(ME);
    expect(users.get(ME)).toMatchObject({ profile_url: SLUG_PAGE, ...CARD_CLEARED, checked: 0 });
    // A header to another page.
    users.set(ME, row({ profile_url: SLUG_PAGE, checked: DAY, ...old }));
    await noteProfile(ME, GUID);
    expect(users.get(ME)).toMatchObject({ profile_url: PAGE, ...CARD_CLEARED, checked: 0 });
  });
  it('the same page keeps its card: a re-lock or the same header, even when the re-read fails', async () => {
    const card = { game_name: 'Kadrxy 620km/h', game_icon: 38, game_prestige: 12, game_level: 45 };
    vi.stubGlobal('fetch', vi.fn(async () => new Response('down', { status: 503 })));
    users.set(ME, row({ profile_url: SLUG_PAGE, checked: 0, ...card }));
    await lockProfile(ME, SLUG_PAGE, 'ignored');
    await refreshProfile(ME);
    expect(users.get(ME)).toMatchObject({ profile_url: SLUG_PAGE, profile_locked: true, ...card });
    users.set(ME, row({ profile_url: PAGE, checked: DAY + 1, ...card }));
    await noteProfile(ME, GUID);
    expect(users.get(ME)).toMatchObject({ profile_url: PAGE, ...card, checked: 0 });
  });
  it('a changing header fetches at most once per 10 minutes', async () => {
    const OTHER_GUID = '1f8fad5b-d9cb-469f-a165-70867728950e';
    const f = vi.fn(async () => new Response(KADRXY));
    vi.stubGlobal('fetch', f);
    await noteProfile(ME, GUID);
    expect(f).toHaveBeenCalledTimes(1);
    // A minute later, another GUID, then back: nothing changes, nothing is fetched.
    users.get(ME)!.checked = 1;
    await noteProfile(ME, OTHER_GUID);
    await noteProfile(ME, GUID);
    await noteProfile(ME, OTHER_GUID);
    expect(f).toHaveBeenCalledTimes(1);
    expect(users.get(ME)!.profile_url).toBe(PAGE);
    // Ten minutes after the check, the switch lands and is read once.
    users.get(ME)!.checked = 10;
    await noteProfile(ME, OTHER_GUID);
    await noteProfile(ME, GUID);
    expect(f).toHaveBeenCalledTimes(2);
    expect(users.get(ME)!.profile_url).toBe(`https://outlasttrialsstats.com/profile/${OTHER_GUID}`);
  });
  it("the owner's link is not held back by the header cooldown", async () => {
    const f = vi.fn(async () => new Response(REORDERED));
    vi.stubGlobal('fetch', f);
    users.set(ME, row({ profile_url: PAGE, checked: 1 }));
    await lockProfile(ME, SLUG_PAGE, 'ignored');
    await refreshProfile(ME);
    expect(f).toHaveBeenCalledTimes(1);
    expect(users.get(ME)).toMatchObject({ profile_url: SLUG_PAGE, game_name: 'Ali & Veli', checked: 0 });
  });
  it('a database error never escapes', async () => {
    vi.mocked(sql).mockReturnValue(fakeSql(() => Promise.reject(new Error('db down'))).q);
    await expect(noteProfile(ME, GUID)).resolves.toBeUndefined();
    await expect(refreshProfile(ME)).resolves.toBeUndefined();
  });
});

describe('GET /api/session and X-Profile', () => {
  beforeEach(() => {
    vi.mocked(authenticate).mockResolvedValue({ ok: true, user: { id: ME, name: 'Ben' } });
    vi.mocked(waitUntil).mockClear();
  });
  it('answers at once and hands the profile work to waitUntil', async () => {
    vi.stubGlobal('fetch', vi.fn(async () => new Response(KADRXY)));
    const res = await sessionGET(new Request('https://x.test/api/session', { headers: { 'x-profile': GUID } }));
    expect(await res.json()).toEqual({ ok: true, user: { id: ME, name: 'Ben' }, latest: null, codesVersion: 'abcdefabcdef' });
    expect(waitUntil).toHaveBeenCalledTimes(1);
    await vi.mocked(waitUntil).mock.calls[0][0];
    expect(users.get(ME)).toMatchObject({ profile_url: PAGE, game_level: 45 });
  });
  it('ignores a header that is not a lowercase GUID', async () => {
    await sessionGET(new Request('https://x.test/api/session', { headers: { 'x-profile': 'https://evil.example' } }));
    await vi.mocked(waitUntil).mock.calls[0][0];
    expect(users.get(ME)!.profile_url).toBeNull();
  });
});
