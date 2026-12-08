import { createHash, randomBytes } from 'node:crypto';

export const randomHex128 = (): string => randomBytes(16).toString('hex');
export const newToken = (): string => randomBytes(32).toString('base64url');

export const hashToken = (token: string, pepper: string): string =>
  createHash('sha256').update(token + pepper).digest('hex');

export function escapeHtml(s: string): string {
  return s.replace(/[&<>"']/g, (c) => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' })[c]!);
}

export function bearer(header: string | null): string | null {
  if (!header) return null;
  const m = /^Bearer ([A-Za-z0-9_-]{20,100})$/.exec(header);
  return m ? m[1] : null;
}

/**
 * A name other apps may show: control and format characters (bidi, zero-width) and the line and paragraph separators
 * (U+2028, U+2029) removed, trimmed, cut to `max` code points. Empty when nothing is left.
 */
export function cleanName(v: unknown, max: number): string {
  if (typeof v !== 'string') return '';
  return Array.from(v.replace(/[\p{Cc}\p{Cf}\p{Zl}\p{Zp}]/gu, '').trim()).slice(0, max).join('').trim();
}

/** Display name: member nick, else global name, else username (each cleaned, at most 64 code points). */
export function pickName(nick: unknown, globalName: unknown, username: unknown): string {
  for (const v of [nick, globalName, username]) {
    const name = cleanName(v, 64);
    if (name) return name;
  }
  return 'bilinmeyen';
}

/** Version from a tag like v1.2.3 (or 1.2.3); null when not a plain x.y.z. */
export function versionFromTag(tag: unknown): string | null {
  if (typeof tag !== 'string') return null;
  const m = /^v?(\d+\.\d+\.\d+)$/.exec(tag.trim());
  return m ? m[1].split('.').map(Number).join('.') : null;
}

/** Neutralise mass mentions and markdown-sensitive characters coming from user-controlled names. */
export function safeDiscordName(name: string): string {
  return name.replace(/[*_`~|>\\@[\]()<#]/g, '').slice(0, 64) || 'bilinmeyen';
}
