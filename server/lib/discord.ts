import { baseUrl, env } from './env.js';

const API = 'https://discord.com/api/v10';
const SNOWFLAKE = /^[0-9]{5,25}$/;

const botHeaders = () => ({ authorization: `Bot ${env('DISCORD_BOT_TOKEN')}`, 'user-agent': `DiscordBot (${baseUrl()}, 1.0)` });

export interface DiscordUser {
  id: string;
  username: string;
  globalName?: string;
}

/** Exchanges the OAuth code and reads /users/@me; null on any failure. */
export async function exchangeCode(code: string, redirectUri: string): Promise<DiscordUser | null> {
  try {
    const tokenRes = await fetch(`${API}/oauth2/token`, {
      method: 'POST',
      headers: { 'content-type': 'application/x-www-form-urlencoded' },
      signal: AbortSignal.timeout(5000),
      body: new URLSearchParams({
        client_id: env('DISCORD_CLIENT_ID'),
        client_secret: env('DISCORD_CLIENT_SECRET'),
        grant_type: 'authorization_code',
        code,
        redirect_uri: redirectUri,
      }),
    });
    if (!tokenRes.ok) return null;
    const { access_token } = (await tokenRes.json()) as { access_token?: string };
    if (!access_token) return null;
    const me = await fetch(`${API}/users/@me`, { headers: { authorization: `Bearer ${access_token}` }, signal: AbortSignal.timeout(5000) });
    if (!me.ok) return null;
    const u = (await me.json()) as { id?: string; username?: string; global_name?: string };
    if (!u.id || !/^\d{1,25}$/.test(u.id)) return null;
    return { id: u.id, username: u.username ?? '', globalName: u.global_name ?? undefined };
  } catch {
    return null;
  }
}

/** Posts to a channel without pinging anyone; never throws. */
export async function post(channelEnv: 'DISCORD_LOG_CHANNEL_ID' | 'DISCORD_CONTRIB_CHANNEL_ID', content: string): Promise<void> {
  try {
    await fetch(`${API}/channels/${env(channelEnv)}/messages`, {
      method: 'POST',
      headers: { ...botHeaders(), 'content-type': 'application/json' },
      signal: AbortSignal.timeout(5000),
      body: JSON.stringify({ content: content.slice(0, 1900), allowed_mentions: { parse: [] }, flags: 4 }),
    });
  } catch {
    // failures are ignored by contract
  }
}

export interface OwnerLookup {
  /** Discord answered 200 to the bot token. */
  reached: boolean;
  /** The owner's user id (`team.owner_user_id`, else `owner.id`), or null. */
  id: string | null;
}

let owner: string | null = null;

/** How long `ownerId` answers null without asking Discord after a lookup that gave no owner (per instance). */
export const OWNER_RETRY_MS = 60_000;

/** When the last lookup gave no owner (`Date.now()`); null before any lookup and after a success. */
let failedAt: number | null = null;

/**
 * GET /applications/@me with the bot token (5 s); always asks Discord (/api/health reads it live). A success is cached for
 * the life of the instance and replaces a remembered failure at once; a lookup with no owner is remembered for
 * OWNER_RETRY_MS. Never throws.
 */
export async function lookupOwner(): Promise<OwnerLookup> {
  const found = await askOwner();
  if (found.id) {
    owner = found.id;
    failedAt = null;
  } else {
    failedAt = Date.now();
  }
  return found;
}

async function askOwner(): Promise<OwnerLookup> {
  try {
    const res = await fetch(`${API}/applications/@me`, { headers: botHeaders(), signal: AbortSignal.timeout(5000) });
    if (res.status !== 200) return { reached: false, id: null };
    const app = (await res.json().catch(() => null)) as { team?: { owner_user_id?: unknown } | null; owner?: { id?: unknown } | null } | null;
    const candidate = app?.team?.owner_user_id ?? app?.owner?.id;
    const id = typeof candidate === 'string' && SNOWFLAKE.test(candidate) ? candidate : null;
    return { reached: true, id };
  } catch {
    return { reached: false, id: null };
  }
}

/**
 * The app owner's user id, from memory after the first success; null (not the owner) when the lookup fails. Within
 * OWNER_RETRY_MS of a lookup that gave no owner it answers null at once, so a Discord outage does not make every session
 * check of a non-contributor wait for the 5 s timeout.
 */
export async function ownerId(): Promise<string | null> {
  if (owner) return owner;
  if (failedAt !== null && Date.now() - failedAt < OWNER_RETRY_MS) return null;
  return (await lookupOwner()).id;
}

/** The owner id this instance has already looked up, without asking Discord; null before the first success. */
export const knownOwner = (): string | null => owner;

/** Bulk overwrite of the global commands: PUT /applications/{DISCORD_CLIENT_ID}/commands. True only on 200. */
export async function registerCommands(commands: unknown): Promise<boolean> {
  try {
    const res = await fetch(`${API}/applications/${encodeURIComponent(env('DISCORD_CLIENT_ID'))}/commands`, {
      method: 'PUT',
      headers: { ...botHeaders(), 'content-type': 'application/json' },
      signal: AbortSignal.timeout(5000),
      body: JSON.stringify(commands),
    });
    return res.status === 200;
  } catch {
    return false;
  }
}
