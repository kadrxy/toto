// The contributor's Outlast profile: the public link preview (og: tags) of their outlasttrialsstats.com page.
import { sql } from './db.js';
import { cleanName } from './security.js';

export const PROFILE_ORIGIN = 'https://outlasttrialsstats.com';

const GUID = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/;
const LINK =
  /^https:\/\/outlasttrialsstats\.com\/(?:@([A-Za-z0-9._-]{1,64})|profile\/([0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}))\/?$/;
const ICON = /^https:\/\/outlasttrialsstats\.com\/game-assets\/player_icon_([0-9]{2})\.webp$/;
const TITLE_SUFFIX = ' - The Outlast Trials Stats';
const PRESTIGE = /\bPrestige\s+([0-9]{1,3})(?![0-9])/;
const LEVEL = /\bLevel\s+([0-9]{1,3})(?![0-9])/;

const MAX_HTML = 512 * 1024;
/** The longest meta tag body read; a longer tag is skipped (the site's og tags are a few hundred characters). */
const MAX_TAG = 2048;
/** The end of the head: the og tags are in it, so nothing after it is read or parsed. */
const HEAD_END = /<\/head[\s>]/i;
const MAX_HOPS = 3;
const NAME_MAX = 32;
/**
 * A page change by the user (the app's X-Profile header, the player's own link) makes the page due for a read at once only
 * when the last read is at least this old, so a user causes at most one stats-site fetch per this interval.
 */
const FETCH_COOLDOWN = '10 minutes';
const USER_AGENT = 'Mozilla/5.0 (compatible; TrialsOverlay)';

export interface Preview {
  /** The in-game name (cleaned, at most 32 code points), or null to keep the Discord name. */
  name: string | null;
  /** n of player_icon_<n>, 0..99. */
  icon: number | null;
  prestige: number | null;
  level: number | null;
}

/** The stats page for an X-Profile header (a lowercase GUID with dashes); anything else gives null. */
export function profileUrlFromHeader(v: string | null): string | null {
  return v !== null && GUID.test(v) ? `${PROFILE_ORIGIN}/profile/${v}` : null;
}

/**
 * An outlasttrialsstats link: `https://outlasttrialsstats.com/@<slug>` or `/profile/<guid>`, nothing else (no query, no
 * fragment, no other host or scheme). Normalised: no trailing slash, the GUID lowercased. Null when not one of them.
 */
export function parseProfileLink(v: unknown): string | null {
  if (typeof v !== 'string') return null;
  const m = LINK.exec(v.trim());
  if (!m) return null;
  return m[1] !== undefined ? `${PROFILE_ORIGIN}/@${m[1]}` : `${PROFILE_ORIGIN}/profile/${m[2].toLowerCase()}`;
}

/** Only these normalised page shapes are ever fetched. */
export const isProfileUrl = (v: unknown): v is string => typeof v === 'string' && parseProfileLink(v) === v;

const NAMED: Record<string, string> = {
  amp: '&',
  lt: '<',
  gt: '>',
  quot: '"',
  apos: "'",
  nbsp: String.fromCharCode(0xa0),
  mdash: String.fromCharCode(0x2014),
  ndash: String.fromCharCode(0x2013),
  middot: String.fromCharCode(0xb7),
  hellip: String.fromCharCode(0x2026),
};

/** Decodes numeric entities and the few named ones these pages use; unknown names stay as written. */
export function decodeEntities(s: string): string {
  return s.replace(/&(#[0-9]{1,7}|#[xX][0-9a-fA-F]{1,6}|[A-Za-z]{2,8});/g, (all, e: string) => {
    if (e[0] === '#') {
      const n = e[1] === 'x' || e[1] === 'X' ? parseInt(e.slice(2), 16) : parseInt(e.slice(1), 10);
      return n > 0 && n <= 0x10ffff && (n < 0xd800 || n > 0xdfff) ? String.fromCodePoint(n) : '';
    }
    return NAMED[e] ?? all;
  });
}

/** The text before the head ends (all of it when there is no `</head>`). */
const headOf = (html: string): string => {
  const end = html.search(HEAD_END);
  return end >= 0 ? html.slice(0, end) : html;
};

/**
 * The bodies of the `<meta ...>` tags, each at most MAX_TAG characters (a longer one is skipped). One pass: each tag ends at
 * the first `>` after it, found once and shared by every tag before it, so a page of unclosed tags costs linear time.
 */
function metaBodies(html: string): string[] {
  const out: string[] = [];
  const start = /<meta(?=[\s/>])/gi;
  let close = -1;
  for (let m = start.exec(html); m !== null; m = start.exec(html)) {
    const from = m.index + m[0].length;
    if (close < from) {
      close = html.indexOf('>', from);
      if (close < 0) break;
    }
    if (close - from <= MAX_TAG) out.push(html.slice(from, close));
    // A `<meta` inside this tag's body is not a tag of its own: go on after its `>`.
    start.lastIndex = close + 1;
  }
  return out;
}

const isSpace = (c: string): boolean => c === ' ' || c === '\t' || c === '\n' || c === '\r' || c === '\f';

/** The attributes of one tag body (names lowercased, the first of a name wins), any order and quoting. One pass. */
function attributesOf(body: string): Map<string, string> {
  const attrs = new Map<string, string>();
  const n = body.length;
  let i = 0;
  while (i < n) {
    while (i < n && (isSpace(body[i]) || body[i] === '/')) i++;
    const nameStart = i;
    while (i < n && !isSpace(body[i]) && body[i] !== '=' && body[i] !== '/') i++;
    const name = body.slice(nameStart, i).toLowerCase();
    let j = i;
    while (j < n && isSpace(body[j])) j++;
    let value = '';
    if (j < n && body[j] === '=') {
      i = j + 1;
      while (i < n && isSpace(body[i])) i++;
      const quote = body[i];
      if (quote === '"' || quote === "'") {
        const end = body.indexOf(quote, i + 1);
        value = body.slice(i + 1, end < 0 ? n : end);
        i = end < 0 ? n : end + 1;
      } else {
        const valueStart = i;
        while (i < n && !isSpace(body[i])) i++;
        value = body.slice(valueStart, i);
      }
    }
    if (name !== '' && !attrs.has(name)) attrs.set(name, value);
  }
  return attrs;
}

/** The og: meta tags in the head of a page (first one wins), any attribute order and quoting, entities decoded. */
export function ogTags(html: string): Map<string, string> {
  const out = new Map<string, string>();
  for (const body of metaBodies(headOf(html))) {
    const attrs = attributesOf(body);
    const key = (attrs.get('property') ?? attrs.get('name') ?? '').trim().toLowerCase();
    const content = attrs.get('content');
    if (key.startsWith('og:') && content !== undefined && !out.has(key)) out.set(key, decodeEntities(content));
  }
  return out;
}

const number = (text: string, re: RegExp): number | null => {
  const m = re.exec(text);
  return m ? Number(m[1]) : null;
};

/**
 * The preview of a stats page, or null when it is not one (no `og:title` ending in ` - The Outlast Trials Stats`).
 * og:title `Kadrxy 620km/h - The Outlast Trials Stats`; og:description `<name> — Steam · Prestige 12 · Level 45. ...`;
 * og:image `https://outlasttrialsstats.com/game-assets/player_icon_38.webp`.
 */
export function parsePreview(html: string): Preview | null {
  const og = ogTags(html);
  const title = og.get('og:title');
  if (title === undefined) return null;
  const cut = title.lastIndexOf(TITLE_SUFFIX);
  if (cut < 0) return null;
  const rawName = title.slice(0, cut);
  // The description starts with the name; numbers are read after it, so a name like "Level 5" cannot fool them.
  let description = og.get('og:description') ?? '';
  if (rawName && description.startsWith(rawName)) description = description.slice(rawName.length);
  const icon = ICON.exec((og.get('og:image') ?? '').trim());
  return {
    name: cleanName(rawName, NAME_MAX) || null,
    icon: icon ? Number(icon[1]) : null,
    prestige: number(description, PRESTIGE),
    level: number(description, LEVEL),
  };
}

/**
 * The page up to its `</head>` (exclusive), decoded as UTF-8, reading at most MAX_HTML bytes; the rest is not read. Each
 * chunk is searched once together with the last few characters before it (never the whole text so far), and the chunks
 * are joined once at the end, so a page sent in many tiny chunks stays linear.
 */
async function readHead(res: Response): Promise<string> {
  const reader = res.body?.getReader();
  if (!reader) return '';
  const decoder = new TextDecoder();
  const parts: string[] = [];
  let length = 0;
  let tail = '';
  let size = 0;
  try {
    while (size < MAX_HTML) {
      const { done, value } = await reader.read();
      if (done) break;
      const part = value.subarray(0, MAX_HTML - size);
      size += part.length;
      const chunk = decoder.decode(part, { stream: true });
      const window = tail + chunk;
      const end = window.search(HEAD_END);
      if (end >= 0) return (parts.join('') + chunk).slice(0, length - tail.length + end);
      parts.push(chunk);
      length += chunk.length;
      tail = window.slice(-7);
    }
    parts.push(decoder.decode());
    return parts.join('');
  } finally {
    await reader.cancel().catch(() => {});
  }
}

/**
 * GETs a stats page (5 s in all, no auth, a generic user agent, read up to `</head>` and at most 512 KiB) and parses its preview. Redirects
 * are followed by hand, at most 3, and only to another allowed stats page. Null on any failure. Never throws.
 */
export async function fetchPreview(url: string): Promise<Preview | null> {
  const signal = AbortSignal.timeout(5000);
  let target: string | null = url;
  try {
    for (let hop = 0; hop < MAX_HOPS && target !== null; hop++) {
      if (!isProfileUrl(target)) return null;
      const res: Response = await fetch(target, { headers: { 'user-agent': USER_AGENT, accept: 'text/html' }, redirect: 'manual', signal });
      if (res.status >= 300 && res.status < 400) {
        const location = res.headers.get('location');
        await res.body?.cancel().catch(() => {});
        target = location ? parseProfileLink(new URL(location, target).href) : null;
        continue;
      }
      if (res.status !== 200) {
        await res.body?.cancel().catch(() => {});
        return null;
      }
      return parsePreview(await readHead(res));
    }
    return null;
  } catch {
    return null;
  }
}

/**
 * Reads the stored stats page again when it changed or its preview is older than 24 h, and a page the player changed inside
 * FETCH_COOLDOWN (`game_pending`) once the cooldown is over. The check time is claimed first in one statement (which also
 * clears the marker), so one instance fetches, a user's reads are at least FETCH_COOLDOWN apart and a failure is not
 * retried before 24 h; a failure keeps the stored preview. Never throws.
 */
export async function refreshProfile(id: string): Promise<void> {
  try {
    const q = sql();
    const claimed = (await q`UPDATE users SET game_checked_at = now(), game_pending = false
      WHERE discord_id = ${id} AND profile_url IS NOT NULL
        AND (game_checked_at IS NULL OR game_checked_at < now() - interval '24 hours'
          OR (game_pending AND game_checked_at < now() - ${FETCH_COOLDOWN}::interval))
      RETURNING profile_url`) as { profile_url: string }[];
    const url = claimed[0]?.profile_url;
    if (!isProfileUrl(url)) return;
    const p = await fetchPreview(url);
    if (!p) return;
    await q`UPDATE users SET game_name = ${p.name}, game_icon = ${p.icon}, game_prestige = ${p.prestige}, game_level = ${p.level}
      WHERE discord_id = ${id} AND profile_url = ${url}`;
  } catch {
    // the next check after 24 h tries again
  }
}

/**
 * A session check: an X-Profile GUID becomes the caller's stats page unless one is locked (a change makes the
 * preview due), then the preview is refreshed when due. A header change lands only when the last check is at least 10
 * minutes old, so a header that keeps changing gives at most one fetch per user per 10 minutes (the app re-sends it every
 * 5 minutes, so a real switch waits at most 10). Never throws.
 */
export async function noteProfile(id: string, header: string | null): Promise<void> {
  const url = profileUrlFromHeader(header);
  try {
    if (url) {
      // Another page: the stored card was the old page's, so it goes (the refresh below fills it from the new page).
      await sql()`UPDATE users SET profile_url = ${url}, game_checked_at = NULL,
          game_name = NULL, game_icon = NULL, game_prestige = NULL, game_level = NULL
        WHERE discord_id = ${id} AND NOT profile_locked AND profile_url IS DISTINCT FROM ${url}
          AND (game_checked_at IS NULL OR game_checked_at < now() - ${FETCH_COOLDOWN}::interval)`;
    }
  } catch {
    return;
  }
  await refreshProfile(id);
}

/**
 * A link the owner sets from the bot for any Discord account (the player's own, from the app, is setProfileLink): it wins
 * over what the app's header sends (locked) and makes the preview due. Another page than the stored one clears the stored
 * card (it was the old page's); the same page keeps it until the re-read. A user who has never signed in gets a users row
 * named from Discord.
 */
export async function lockProfile(id: string, url: string, name: string): Promise<void> {
  await sql()`INSERT INTO users (discord_id, name, profile_url, profile_locked) VALUES (${id}, ${name}, ${url}, true)
    ON CONFLICT (discord_id) DO UPDATE SET profile_url = EXCLUDED.profile_url, profile_locked = true, game_checked_at = NULL,
      game_name = CASE WHEN users.profile_url IS DISTINCT FROM EXCLUDED.profile_url THEN NULL ELSE users.game_name END,
      game_icon = CASE WHEN users.profile_url IS DISTINCT FROM EXCLUDED.profile_url THEN NULL ELSE users.game_icon END,
      game_prestige = CASE WHEN users.profile_url IS DISTINCT FROM EXCLUDED.profile_url THEN NULL ELSE users.game_prestige END,
      game_level = CASE WHEN users.profile_url IS DISTINCT FROM EXCLUDED.profile_url THEN NULL ELSE users.game_level END`;
}

/**
 * The player's own link (Ayarlar), locked like the owner's but never a fetch trigger: the same page as the stored one
 * changes nothing (a page the header set is only locked); another page clears the old card and is due for a read at once
 * only when the last read is older than FETCH_COOLDOWN, else it is marked `game_pending` and the first refresh after the
 * cooldown reads it. The caller is signed in, so the users row exists; the insert only covers a row removed meanwhile.
 * True when the page is due now (the caller reads it after the answer).
 */
export async function setProfileLink(id: string, url: string, name: string): Promise<boolean> {
  const rows = (await sql()`INSERT INTO users (discord_id, name, profile_url, profile_locked) VALUES (${id}, ${name}, ${url}, true)
    ON CONFLICT (discord_id) DO UPDATE SET profile_url = EXCLUDED.profile_url, profile_locked = true,
      game_checked_at = CASE WHEN users.profile_url IS DISTINCT FROM EXCLUDED.profile_url
        AND (users.game_checked_at IS NULL OR users.game_checked_at < now() - ${FETCH_COOLDOWN}::interval) THEN NULL ELSE users.game_checked_at END,
      game_pending = users.game_pending OR users.profile_url IS DISTINCT FROM EXCLUDED.profile_url,
      game_name = CASE WHEN users.profile_url IS DISTINCT FROM EXCLUDED.profile_url THEN NULL ELSE users.game_name END,
      game_icon = CASE WHEN users.profile_url IS DISTINCT FROM EXCLUDED.profile_url THEN NULL ELSE users.game_icon END,
      game_prestige = CASE WHEN users.profile_url IS DISTINCT FROM EXCLUDED.profile_url THEN NULL ELSE users.game_prestige END,
      game_level = CASE WHEN users.profile_url IS DISTINCT FROM EXCLUDED.profile_url THEN NULL ELSE users.game_level END
    WHERE users.profile_url IS DISTINCT FROM EXCLUDED.profile_url OR NOT users.profile_locked
    RETURNING game_checked_at IS NULL AS due`) as { due: boolean }[];
  return rows[0]?.due === true;
}

/**
 * The player cleared their link: no stats page, no card, unlocked (the X-Profile header may set a page again). The last
 * read time stays, so clearing and setting again cannot skip FETCH_COOLDOWN.
 */
export async function unlockProfile(id: string): Promise<void> {
  await sql()`UPDATE users SET profile_url = NULL, profile_locked = false, game_pending = false,
      game_name = NULL, game_icon = NULL, game_prestige = NULL, game_level = NULL
    WHERE discord_id = ${id}`;
}

/** The user's stored stats page, or null (none, not a normalised page, or the read failed). Never throws. */
export async function profileOf(id: string): Promise<string | null> {
  try {
    const rows = (await sql()`SELECT profile_url FROM users WHERE discord_id = ${id}`) as { profile_url: unknown }[];
    const url = rows[0]?.profile_url;
    return isProfileUrl(url) ? url : null;
  } catch {
    return null;
  }
}
