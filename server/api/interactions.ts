import { waitUntil } from '@vercel/functions';
import { allow, allowedIds, disallow } from '../lib/access.js';
import {
  IZIN,
  OPTION_LINK,
  OPTION_USER,
  SUB_ALLOW,
  SUB_LIST,
  SUB_PROFILE,
  SUB_REMOVE,
  USER_ALLOW,
  USER_REMOVE,
  isSnowflake,
  parseAllowButton,
} from '../lib/commands.js';
import { ensureSchema } from '../lib/db.js';
import { ownerId, post } from '../lib/discord.js';
import { json } from '../lib/http.js';
import {
  msgAllowed,
  msgDisallowed,
  replyAllowed,
  replyAlreadyAllowed,
  replyBadLink,
  replyDisallowed,
  replyFailed,
  replyList,
  replyNotAllowedBefore,
  replyNotOwner,
  replyOwnerAlways,
  replyOwnerKept,
  replyProfileSaved,
  replyUnknown,
  withProfile,
} from '../lib/messages.js';
import { lockProfile, parseProfileLink, refreshProfile } from '../lib/profile.js';
import { pickName } from '../lib/security.js';
import { verifyInteraction } from '../lib/signature.js';

const MAX_BODY = 64 * 1024;

const PING = 1;
const APPLICATION_COMMAND = 2;
const MESSAGE_COMPONENT = 3;
const CHAT_INPUT = 1;
const USER_COMMAND = 2;

interface CommandOption {
  name?: unknown;
  value?: unknown;
  options?: CommandOption[];
}

interface Interaction {
  type?: unknown;
  member?: { user?: { id?: unknown } };
  user?: { id?: unknown };
  data?: {
    type?: unknown;
    name?: unknown;
    target_id?: unknown;
    options?: CommandOption[];
    custom_id?: unknown;
    resolved?: { users?: Record<string, { username?: unknown; global_name?: unknown } | undefined> };
  };
}

/** An ephemeral answer seen only by the person who used the command, with no mention pings. */
const say = (content: string): Response => json({ type: 4, data: { content, flags: 64, allowed_mentions: { parse: [] } } });

/** Edits the message that holds the pressed button and takes the button away; the edit links mentions without parsing them. */
const edit = (content: string): Response => json({ type: 7, data: { content, components: [], allowed_mentions: { parse: [] } } });

/** A #log post runs after the answer is sent (Discord wants the answer within 3 s); post() never throws. */
const logLater = (content: string): void => waitUntil(post('DISCORD_LOG_CHANNEL_ID', content));

type AllowResult = 'added' | 'already' | 'owner';

async function allowUser(owner: string, id: string): Promise<AllowResult> {
  if (id === owner) {
    // The owner is always allowed; the row keeps them in when the owner lookup fails (a Discord outage).
    await allow(id);
    return 'owner';
  }
  if (!(await allow(id))) return 'already';
  logLater(msgAllowed(owner, id));
  return 'added';
}

async function allowText(owner: string, id: unknown): Promise<string> {
  if (!isSnowflake(id)) return replyUnknown;
  const r = await allowUser(owner, id);
  return r === 'owner' ? replyOwnerAlways(id) : r === 'added' ? replyAllowed(id) : replyAlreadyAllowed(id);
}

async function removeText(owner: string, id: unknown): Promise<string> {
  if (!isSnowflake(id)) return replyUnknown;
  if (id === owner) return replyOwnerKept;
  if (!(await disallow(id))) return replyNotAllowedBefore(id);
  logLater(msgDisallowed(owner, id));
  return replyDisallowed(id);
}

const optionOf = (sub: CommandOption | undefined, name: string): unknown =>
  Array.isArray(sub?.options) ? sub.options.find((o) => o?.name === name)?.value : undefined;

/**
 * The owner's profile link for a user: locked (the app's X-Profile no longer replaces it) and read at once after the answer.
 * A user who has never signed in gets a users row named from Discord's resolved user, as a sign-in would name it.
 */
async function saveProfile(data: NonNullable<Interaction['data']>, id: string, url: string): Promise<void> {
  const user = data.resolved?.users?.[id];
  await lockProfile(id, url, pickName(null, user?.global_name, user?.username));
  waitUntil(refreshProfile(id));
}

async function command(owner: string, data: NonNullable<Interaction['data']>): Promise<Response> {
  if (data.type === CHAT_INPUT && data.name === IZIN) {
    const sub = Array.isArray(data.options) ? data.options[0] : undefined;
    const target = optionOf(sub, OPTION_USER);
    const link = optionOf(sub, OPTION_LINK);
    if (sub?.name === SUB_ALLOW && link === undefined) return say(await allowText(owner, target));
    if (sub?.name === SUB_ALLOW || sub?.name === SUB_PROFILE) {
      // Both checks come first: a bad link changes nothing, not even the allowlist.
      if (!isSnowflake(target)) return say(replyUnknown);
      const url = parseProfileLink(link);
      if (url === null) return say(replyBadLink);
      const text = sub.name === SUB_ALLOW ? withProfile(await allowText(owner, target)) : replyProfileSaved(target);
      await saveProfile(data, target, url);
      return say(text);
    }
    if (sub?.name === SUB_REMOVE) return say(await removeText(owner, target));
    if (sub?.name === SUB_LIST) return say(replyList(await allowedIds()));
  }
  if (data.type === USER_COMMAND && data.name === USER_ALLOW) return say(await allowText(owner, data.target_id));
  if (data.type === USER_COMMAND && data.name === USER_REMOVE) return say(await removeText(owner, data.target_id));
  return say(replyUnknown);
}

async function button(owner: string, data: NonNullable<Interaction['data']>): Promise<Response> {
  const id = parseAllowButton(data.custom_id);
  if (!id) return say(replyUnknown);
  return edit((await allowUser(owner, id)) === 'owner' ? replyOwnerAlways(id) : replyAllowed(id));
}

/** Discord's interactions endpoint: signed requests only, every action owner-only. */
export async function POST(req: Request): Promise<Response> {
  // The signature covers the exact bytes, so the raw text is read before anything else.
  const body = await req.text();
  const signed = body.length <= MAX_BODY && await verifyInteraction(
    process.env.DISCORD_PUBLIC_KEY,
    req.headers.get('x-signature-ed25519'),
    req.headers.get('x-signature-timestamp'),
    body,
    Date.now(),
  );
  if (!signed) return json({ error: 'invalid-signature' }, 401);

  let i: Interaction;
  try {
    i = JSON.parse(body) as Interaction;
  } catch {
    return json({ error: 'invalid' }, 400);
  }
  if (typeof i !== 'object' || i === null) return json({ error: 'invalid' }, 400);
  if (i.type === PING) return json({ type: 1 });
  if (i.type !== APPLICATION_COMMAND && i.type !== MESSAGE_COMPONENT) return json({ error: 'invalid' }, 400);

  const actor = i.member?.user?.id ?? i.user?.id;
  // The owner lookup and the schema run at the same time; the schema result is awaited below.
  const schema = ensureSchema();
  schema.catch(() => {});
  const owner = await ownerId();
  if (owner === null) return say(replyFailed);
  if (actor !== owner) return say(replyNotOwner);
  const data = typeof i.data === 'object' && i.data !== null ? i.data : {};
  try {
    await schema;
    return i.type === APPLICATION_COMMAND ? await command(owner, data) : await button(owner, data);
  } catch {
    return say(replyFailed);
  }
}
