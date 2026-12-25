import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { fakeSql, textOf } from './fake-sql.js';

vi.mock('../lib/db.js', () => ({ ensureSchema: vi.fn(async () => {}), sql: vi.fn() }));
vi.mock('../lib/auth.js', () => ({ authenticate: vi.fn() }));
vi.mock('../lib/github.js', () => ({ latestRelease: vi.fn(async () => null) }));
vi.mock('../lib/store.js', () => ({ communityFor: vi.fn(async () => ({ version: 'abcdefabcdef', entries: [], contributors: [] })) }));
vi.mock('@vercel/functions', () => ({ waitUntil: vi.fn() }));

import { waitUntil } from '@vercel/functions';
import { GET as sessionGET, POST as sessionPOST } from '../api/session.js';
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
    const timeOf = (run: () => void) => {
      const t = performance.now();
      run();
      return performance.now() - t;
    };
    const median = (times: number[]) => [...times].sort((x, y) => x - y)[Math.floor(times.length / 2)];
    const repeat = (n: number, run: () => void) => median(Array.from({ length: n }, () => timeOf(run)));
    // What the bound proves: the 512 KiB page may cost at most 24x the 64 KiB page (the same shape, 8x smaller; linear
    // parsing is about 8x, quadratic about 64x), with a 100 ms floor so a baseline of a few microseconds cannot make the
    // bound tighter than timer and load noise. Both sides are medians of several runs after a warm-up. The control below
    // shows the same bound rejects a quadratic scan; it is a stand-in, not the real parser's worst case.
    const bound = (baseline: number) => Math.max(24 * baseline, 100);
    const hostiles = (size: number) => {
      const fill = (unit: string) => unit.repeat(Math.ceil(size / unit.length)).slice(0, size);
      return [
        fill('<meta '),
        fill('<meta content="'),
        `<meta ${fill('a')}>`,
        fill(`<meta ${'a'.repeat(2040)}>`),
        fill(`<meta ${'a='.repeat(1000)}>`),
        fill('<meta property="og:title" content=\'x - The Outlast Trials Stats'),
        fill('&#x2014;'),
        fill(`${'<meta '.repeat(300)}>`),
      ];
    };
    const small = hostiles(64 * 1024);
    const big = hostiles(512 * 1024);
    for (const page of [...small, ...big]) parsePreview(page); // warm-up
    big.forEach((page, i) => {
      const baseline = repeat(5, () => parsePreview(small[i]));
      const cost = repeat(3, () => parsePreview(page));
      // The timing goes into the failure message only, so a passing run prints nothing.
      const timing = `linear-time ${i}: baseline ${baseline.toFixed(2)} ms, page ${cost.toFixed(2)} ms, bound ${bound(baseline).toFixed(2)} ms`;
      expect(cost, `${page.slice(0, 30)} (${timing})`).toBeLessThan(bound(baseline));
    });

    // Control: a deliberately quadratic scan (every position looks at every later one), timed the same way at 8x the size
    // (1 KiB baseline of a few ms, 8 KiB page, well under the test timeout). It proves the ratio rule (page > 24x baseline)
    // catches a quadratic parser on any machine speed; the 100 ms floor above only keeps a sub-millisecond baseline from
    // flaking, so the control does not compare against it.
    let sink = 0;
    const quadratic = (n: number) => {
      const page = 'a'.repeat(n);
      return () => {
        for (let i = 0; i < n; i++) for (let j = i; j < n; j++) if (page.charCodeAt(j) === 0) sink++;
      };
    };
    const controlBase = repeat(5, quadratic(1024));
    const controlCost = repeat(3, quadratic(8 * 1024));
    const controlTiming = `linear-time control: baseline ${controlBase.toFixed(2)} ms, page ${controlCost.toFixed(2)} ms, ratio ${(controlCost / controlBase).toFixed(1)}`;
    expect(controlCost, controlTiming).toBeGreaterThan(24 * controlBase);
    expect(sink).toBe(0);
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
  /** The page changed inside the fetch cooldown: read once the cooldown ends. */
  pending: boolean;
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
  pending: false,
  ...over,
});

// The model applies a clause only when the statement carries it, so a test fails when a clause goes missing.
const has = (text: string, part: string) => text.includes(part);
const HEADER_CLEARS = 'game_checked_at = NULL, game_name = NULL, game_icon = NULL, game_prestige = NULL, game_level = NULL';
// The fetch cooldown is one constant (10 minutes) sent as a parameter, shared by the header and the player's link.
const HEADER_COOLDOWN = 'AND (game_checked_at IS NULL OR game_checked_at < now() - $::interval)';
// A page changed inside the cooldown is claimed once the cooldown is over (not only after 24 h).
const CLAIM_PENDING = 'OR (game_pending AND game_checked_at < now() - $::interval)';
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
      const [url, id, same, cooldown] = v as string[];
      expect(cooldown).toBe('10 minutes');
      const u = users.get(id);
      const cooling = has(text, HEADER_COOLDOWN) && u?.checked !== null && u!.checked < 10;
      if (u && !u.profile_locked && u.profile_url !== same && !cooling) {
        Object.assign(u, { profile_url: url, checked: null }, has(text, HEADER_CLEARS) ? CARD_CLEARED : {});
      }
      return [];
    }
    if (text.startsWith('UPDATE users SET game_checked_at = now()')) {
      expect(text).toContain("AND (game_checked_at IS NULL OR game_checked_at < now() - interval '24 hours'");
      const u = users.get(v[0] as string);
      const pendingRule = has(text, CLAIM_PENDING);
      if (pendingRule) expect(v[1]).toBe('10 minutes');
      if (!u || u.profile_url === null) return [];
      if (!(u.checked === null || u.checked >= DAY || (pendingRule && u.pending && u.checked >= 10))) return [];
      u.checked = 0;
      if (has(text, 'game_pending = false')) u.pending = false;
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
  // The player's link, the player's clear and the session's read of the stored page, on the same users model as above.
  const UNLOCK: [string, Partial<Row>][] = [
    ['profile_url = NULL', { profile_url: null }],
    ['profile_locked = false', { profile_locked: false }],
    ['game_pending = false', { pending: false }],
    ['game_name = NULL', { game_name: null }],
    ['game_icon = NULL', { game_icon: null }],
    ['game_prestige = NULL', { game_prestige: null }],
    ['game_level = NULL', { game_level: null }],
  ];
  const LINK_START = 'INSERT INTO users (discord_id, name, profile_url, profile_locked) VALUES ($, $, $, true)';
  const LINK_GUARD = 'WHERE users.profile_url IS DISTINCT FROM EXCLUDED.profile_url OR NOT users.profile_locked';
  const LINK_DUE =
    'game_checked_at = CASE WHEN users.profile_url IS DISTINCT FROM EXCLUDED.profile_url ' +
    'AND (users.game_checked_at IS NULL OR users.game_checked_at < now() - $::interval) THEN NULL ELSE users.game_checked_at END';
  const LINK_RETURNING = 'RETURNING game_checked_at IS NULL AS due';
  const LINK_PENDING = 'game_pending = users.game_pending OR users.profile_url IS DISTINCT FROM EXCLUDED.profile_url';
  const COOLDOWN = 10;
  /** Player-link statements that changed the row (passed the guard). */
  let linkWrites: number;

  /** Runs one session call and the work it handed to waitUntil (the header, the preview). */
  const session = async (req: Request) => {
    vi.mocked(waitUntil).mockClear();
    const res = await (req.method === 'POST' ? sessionPOST(req) : sessionGET(req));
    for (const [p] of vi.mocked(waitUntil).mock.calls) await p;
    return (await res.json()) as Record<string, unknown>;
  };
  const withHeader = (guid: string) => new Request('https://x.test/api/session', { headers: { 'x-profile': guid } });
  const setLink = (profile: string) => new Request('https://x.test/api/session', { method: 'POST', body: JSON.stringify({ profile }) });
  const OTHER_PAGE = 'https://outlasttrialsstats.com/@Other';
  /** Every fetch of a stats page, counted. */
  const counting = (html = KADRXY) => {
    const f = vi.fn(async () => new Response(html));
    vi.stubGlobal('fetch', f);
    return f;
  };

  beforeEach(() => {
    vi.mocked(authenticate).mockResolvedValue({ ok: true, user: { id: ME, name: 'Ben', allowed: true } });
    vi.mocked(waitUntil).mockClear();
    linkWrites = 0;
    const model = vi.mocked(sql)();
    const q = (strings: TemplateStringsArray, ...v: unknown[]) => {
      const text = textOf(strings);
      if (text.startsWith('SELECT profile_url FROM users WHERE discord_id = $')) {
        return Promise.resolve().then(() => {
          const u = users.get(v[0] as string);
          return u ? [{ profile_url: u.profile_url }] : [];
        });
      }
      if (text.startsWith('UPDATE users SET profile_url = NULL')) {
        // The clear keeps the last read time: clearing and setting again must not skip the cooldown.
        expect(text).not.toContain('game_checked_at');
        return Promise.resolve().then(() => {
          const u = users.get(v[0] as string);
          if (u) for (const [part, change] of UNLOCK) if (has(text, part)) Object.assign(u, change);
          return [];
        });
      }
      if (text.startsWith(LINK_START) && has(text, LINK_RETURNING)) {
        const [id, name, url, cooldown] = v as string[];
        expect(cooldown).toBe('10 minutes');
        return Promise.resolve().then(() => {
          const u = users.get(id);
          if (!u) {
            users.set(id, row({ name, profile_url: url, profile_locked: true }));
            linkWrites++;
            return [{ due: true }];
          }
          const changed = u.profile_url !== url;
          if (has(text, LINK_GUARD) && !changed && u.profile_locked) return [];
          linkWrites++;
          const cooled = u.checked === null || u.checked >= COOLDOWN;
          if (changed && LOCK_CLEARS.every((part) => has(text, part))) Object.assign(u, CARD_CLEARED);
          if (has(text, LINK_DUE) ? changed && cooled : true) u.checked = null;
          if (has(text, LINK_PENDING)) u.pending ||= changed;
          Object.assign(u, { profile_url: url, profile_locked: true });
          return [{ due: u.checked === null }];
        });
      }
      return model(strings, ...v);
    };
    vi.mocked(sql).mockReturnValue(q as unknown as ReturnType<typeof sql>);
  });
  it('answers at once and hands the profile work to waitUntil', async () => {
    vi.stubGlobal('fetch', vi.fn(async () => new Response(KADRXY)));
    const res = await sessionGET(withHeader(GUID));
    const { profile, ...rest } = (await res.json()) as Record<string, unknown>;
    expect(rest).toEqual({ ok: true, user: { id: ME, name: 'Ben' }, contributor: true, latest: null, codesVersion: 'abcdefabcdef' });
    // Read next to the header work, which is not waited for: the old page or the new one.
    expect([null, PAGE]).toContain(profile);
    expect(waitUntil).toHaveBeenCalledTimes(1);
    await vi.mocked(waitUntil).mock.calls[0][0];
    expect(users.get(ME)).toMatchObject({ profile_url: PAGE, game_level: 45 });
    expect((await session(new Request('https://x.test/api/session'))).profile).toBe(PAGE);
  });
  it('ignores a header that is not a lowercase GUID', async () => {
    await sessionGET(new Request('https://x.test/api/session', { headers: { 'x-profile': 'https://evil.example' } }));
    await vi.mocked(waitUntil).mock.calls[0][0];
    expect(users.get(ME)!.profile_url).toBeNull();
  });
  it('two POSTs with different links within 10 minutes give one fetch', async () => {
    const f = counting();
    expect(await session(setLink(SLUG_PAGE))).toEqual({ ok: true, profile: SLUG_PAGE });
    expect(f).toHaveBeenCalledTimes(1);
    expect(users.get(ME)).toMatchObject({ profile_url: SLUG_PAGE, profile_locked: true, game_name: 'Kadrxy 620km/h', checked: 0 });
    // Nine minutes later another link: stored and locked, the old card gone, no fetch; the read time stays.
    users.get(ME)!.checked = COOLDOWN - 1;
    expect(await session(setLink(OTHER_PAGE))).toEqual({ ok: true, profile: OTHER_PAGE });
    expect(users.get(ME)).toEqual(row({ profile_url: OTHER_PAGE, profile_locked: true, checked: COOLDOWN - 1, pending: true }));
    expect(waitUntil).not.toHaveBeenCalled();
    expect(f).toHaveBeenCalledTimes(1);
  });
  it('change, change again within 10 min, then at 10 min one session check gives exactly one fetch, of the latest page', async () => {
    const f = counting();
    // The header sets the game's page on app start and reads it.
    await session(withHeader(GUID));
    expect(f.mock.calls.map((c) => (c as unknown[])[0])).toEqual([PAGE]);
    // Minutes later the player pastes a link, then corrects it: no fetch inside the cooldown, the session checks read nothing.
    users.get(ME)!.checked = 3;
    await session(setLink(OTHER_PAGE));
    await session(new Request('https://x.test/api/session'));
    users.get(ME)!.checked = 6;
    await session(setLink(SLUG_PAGE));
    users.get(ME)!.checked = COOLDOWN - 1;
    await session(withHeader(GUID));
    expect(f).toHaveBeenCalledTimes(1);
    expect(users.get(ME)).toMatchObject({ profile_url: SLUG_PAGE, profile_locked: true, ...CARD_CLEARED, pending: true });
    // The cooldown is over: the next session check reads the latest page, once.
    users.get(ME)!.checked = COOLDOWN;
    await session(withHeader(GUID));
    expect(f.mock.calls.map((c) => (c as unknown[])[0])).toEqual([PAGE, SLUG_PAGE]);
    expect(users.get(ME)).toMatchObject({ profile_url: SLUG_PAGE, game_name: 'Kadrxy 620km/h', checked: 0, pending: false });
    await session(new Request('https://x.test/api/session'));
    expect(f).toHaveBeenCalledTimes(2);
  });
  it('a waiting read that fails is not tried again before 24 h, like any failed read', async () => {
    const f = counting();
    await session(setLink(SLUG_PAGE));
    users.get(ME)!.checked = 2;
    await session(setLink(OTHER_PAGE));
    vi.stubGlobal('fetch', f.mockImplementation(async () => new Response('down', { status: 503 })));
    users.get(ME)!.checked = COOLDOWN;
    await session(new Request('https://x.test/api/session'));
    expect(f).toHaveBeenCalledTimes(2);
    expect(users.get(ME)).toEqual(row({ profile_url: OTHER_PAGE, profile_locked: true, checked: 0 }));
    users.get(ME)!.checked = 2 * COOLDOWN;
    await session(new Request('https://x.test/api/session'));
    expect(f).toHaveBeenCalledTimes(2);
    users.get(ME)!.checked = DAY;
    await session(new Request('https://x.test/api/session'));
    expect(f).toHaveBeenCalledTimes(3);
  });
  it('the same link twice gives no extra write and no fetch', async () => {
    const f = counting();
    await session(setLink(SLUG_PAGE));
    expect([linkWrites, f.mock.calls.length]).toEqual([1, 1]);
    const before = { ...users.get(ME)! };
    // The same page however it is written, also long after the cooldown.
    users.get(ME)!.checked = before.checked = COOLDOWN + 1;
    for (const same of [SLUG_PAGE, `${SLUG_PAGE}/`, `  ${SLUG_PAGE}  `]) {
      expect(await session(setLink(same))).toEqual({ ok: true, profile: SLUG_PAGE });
    }
    expect([linkWrites, f.mock.calls.length]).toEqual([1, 1]);
    expect(users.get(ME)).toEqual(before);
    // A page the header set (unlocked) is only locked: its card and read time stay, nothing is fetched.
    const card = { game_name: 'Kadrxy 620km/h', game_icon: 38, game_prestige: 12, game_level: 45 };
    users.set(ME, row({ profile_url: PAGE, checked: 3, ...card }));
    expect(await session(setLink(PAGE))).toEqual({ ok: true, profile: PAGE });
    expect(users.get(ME)).toEqual(row({ profile_url: PAGE, profile_locked: true, checked: 3, ...card }));
    expect([linkWrites, f.mock.calls.length]).toEqual([2, 1]);
  });
  it('a POST after the cooldown fetches again', async () => {
    const f = counting(REORDERED);
    await session(setLink(SLUG_PAGE));
    users.get(ME)!.checked = COOLDOWN;
    expect(await session(setLink(OTHER_PAGE))).toEqual({ ok: true, profile: OTHER_PAGE });
    expect(f).toHaveBeenCalledTimes(2);
    expect(f.mock.calls.map((c) => (c as unknown[])[0])).toEqual([SLUG_PAGE, OTHER_PAGE]);
    expect(users.get(ME)).toMatchObject({ profile_url: OTHER_PAGE, profile_locked: true, game_name: 'Ali & Veli', checked: 0 });
  });
  it('"" (clear) never fetches', async () => {
    const f = counting();
    await session(setLink(SLUG_PAGE));
    expect(f).toHaveBeenCalledTimes(1);
    // Clearing and setting again in a loop: the cooldown still holds, only the clear and the lock change.
    for (const link of [OTHER_PAGE, SLUG_PAGE, PAGE]) {
      expect(await session(setLink(''))).toEqual({ ok: true, profile: null });
      expect(users.get(ME)).toEqual(row({ checked: 0, pending: false }));
      expect(await session(setLink(link))).toEqual({ ok: true, profile: link });
    }
    expect(f).toHaveBeenCalledTimes(1);
    // A clear long after the last read fetches nothing either.
    users.get(ME)!.checked = DAY + 1;
    await session(setLink(''));
    expect(f).toHaveBeenCalledTimes(1);
  });
  it('POST {profile: ""} clears the link and the card and unlocks; the next X-Profile may set it again after the cooldown', async () => {
    const f = counting();
    users.set(ME, row({ profile_url: SLUG_PAGE, profile_locked: true, game_name: 'Old', game_icon: 1, game_prestige: 2, game_level: 3, checked: 0 }));
    // Locked: the header changes nothing.
    await session(withHeader(GUID));
    expect(users.get(ME)!.profile_url).toBe(SLUG_PAGE);
    expect(await session(setLink(''))).toEqual({ ok: true, profile: null });
    expect(users.get(ME)).toEqual(row({ name: 'Ben', checked: 0 }));
    // Unlocked, but read a moment ago: the header waits out the cooldown, then sets the page and reads it.
    await session(withHeader(GUID));
    expect(users.get(ME)!.profile_url).toBeNull();
    expect(f).not.toHaveBeenCalled();
    users.get(ME)!.checked = COOLDOWN;
    await session(withHeader(GUID));
    expect(users.get(ME)).toMatchObject({ profile_url: PAGE, profile_locked: false, game_name: 'Kadrxy 620km/h', game_level: 45 });
    expect(f).toHaveBeenCalledTimes(1);
    expect((await session(new Request('https://x.test/api/session'))).profile).toBe(PAGE);
  });
  it("the player's link replaces a bot-set one; X-Profile replaces neither", async () => {
    counting();
    // The owner's link from the bot, then the game's header: the bot's link stays.
    await lockProfile(ME, SLUG_PAGE, 'ignored');
    await refreshProfile(ME);
    await session(withHeader(GUID));
    expect(users.get(ME)).toMatchObject({ profile_url: SLUG_PAGE, profile_locked: true, game_name: 'Kadrxy 620km/h' });
    // The player's own link replaces it, locked, with the old card gone; read a moment ago, so not read again yet.
    const f = counting(REORDERED);
    expect(await session(setLink(`${OTHER_PAGE}/`))).toEqual({ ok: true, profile: OTHER_PAGE });
    expect(users.get(ME)).toMatchObject({ profile_url: OTHER_PAGE, profile_locked: true, ...CARD_CLEARED });
    expect(f).not.toHaveBeenCalled();
    // The header leaves the player's link alone; once the cooldown is over the session check reads the new page.
    users.get(ME)!.checked = COOLDOWN;
    await session(withHeader(GUID));
    expect(users.get(ME)).toMatchObject({ profile_url: OTHER_PAGE, profile_locked: true, game_name: 'Ali & Veli', game_level: 7 });
    expect(f).toHaveBeenCalledTimes(1);
    expect((await session(new Request('https://x.test/api/session'))).profile).toBe(OTHER_PAGE);
  });
});
