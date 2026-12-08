import { COMMANDS, COMMANDS_VERSION } from '../lib/commands.js';
import { COMMANDS_VERSION_KEY, ensureSchema, sql } from '../lib/db.js';
import { lookupOwner, registerCommands } from '../lib/discord.js';
import { json } from '../lib/http.js';
import { envPresence, overallOk, type Check, type CommandsCheck } from '../lib/health.js';
import { publicKey } from '../lib/signature.js';

const DISCORD = 'https://discord.com/api/v10';

async function status(url: string, headers: Record<string, string>): Promise<Check> {
  try {
    const res = await fetch(url, { headers, signal: AbortSignal.timeout(5000) });
    return res.status === 200 ? 'ok' : 'error';
  } catch {
    return 'error';
  }
}

/** Registers the command set when the stored version differs; the version is stored only after Discord answers 200. */
async function syncCommands(canTry: boolean): Promise<CommandsCheck> {
  if (!canTry) return 'pending';
  try {
    const q = sql();
    const rows = (await q`SELECT value FROM meta WHERE key = ${COMMANDS_VERSION_KEY}`) as { value: string }[];
    if (rows[0]?.value === COMMANDS_VERSION) return 'ok';
    if (!(await registerCommands(COMMANDS))) return 'error';
    await q`INSERT INTO meta (key, value) VALUES (${COMMANDS_VERSION_KEY}, ${COMMANDS_VERSION})
            ON CONFLICT (key) DO UPDATE SET value = EXCLUDED.value`;
    return 'ok';
  } catch {
    return 'error';
  }
}

/** Setup check for the owner: no auth, booleans and ok/error/missing/pending only, never a value. */
export async function GET(): Promise<Response> {
  const e = process.env;
  const env = envPresence(e);

  let db: Check = 'missing';
  if (env.DATABASE_URL) {
    try {
      await ensureSchema();
      await sql()`SELECT 1`;
      db = 'ok';
    } catch {
      db = 'error';
    }
  }

  // The bot token reads the application: that is the Discord check and the owner lookup.
  let discord: Check = 'missing';
  let owner = false;
  let channels: Check = 'missing';
  if (env.DISCORD_BOT_TOKEN) {
    const found = await lookupOwner();
    discord = found.reached ? 'ok' : 'error';
    owner = found.id !== null;
    if (env.DISCORD_LOG_CHANNEL_ID && env.DISCORD_CONTRIB_CHANNEL_ID) {
      const headers = {
        authorization: `Bot ${e.DISCORD_BOT_TOKEN}`,
        'user-agent': `DiscordBot (${(e.PUBLIC_BASE_URL ?? 'https://invalid.example').replace(/\/+$/, '')}, 1.0)`,
      };
      const r = await Promise.all(
        [e.DISCORD_LOG_CHANNEL_ID!, e.DISCORD_CONTRIB_CHANNEL_ID!].map((id) => status(`${DISCORD}/channels/${encodeURIComponent(id)}`, headers)),
      );
      channels = r.every((c) => c === 'ok') ? 'ok' : 'error';
    }
  }

  let github: Check = 'missing';
  if (env.GITHUB_TOKEN && env.GITHUB_REPO) {
    github = await status(`https://api.github.com/repos/${e.GITHUB_REPO}`, {
      authorization: `Bearer ${e.GITHUB_TOKEN}`,
      accept: 'application/vnd.github+json',
      'x-github-api-version': '2022-11-28',
      'user-agent': 'TrialsOverlayServer',
    });
  }

  const public_key = (await publicKey(e.DISCORD_PUBLIC_KEY)) !== null;
  // Registration never fails the health check; it only reports.
  const commands = await syncCommands(db === 'ok' && env.DISCORD_BOT_TOKEN && env.DISCORD_CLIENT_ID && env.PUBLIC_BASE_URL);

  const ok = overallOk(env, [db, discord, channels, github, public_key ? 'ok' : 'error', owner ? 'ok' : 'error']);
  return json({ ok, env, db, discord, channels, github, public_key, owner, commands });
}
