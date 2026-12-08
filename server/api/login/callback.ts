import { ensureSchema, sql } from '../../lib/db.js';
import { baseUrl, env } from '../../lib/env.js';
import { mayUse } from '../../lib/access.js';
import { allowButtonId } from '../../lib/commands.js';
import { exchangeCode, post } from '../../lib/discord.js';
import { MAX_DEVICES } from '../../lib/devices.js';
import { html } from '../../lib/http.js';
import { ALLOW_BUTTON_LABEL, msgDeniedNotAllowed, msgLogin, msgRevoked } from '../../lib/messages.js';
import { page } from '../../lib/pages.js';
import { hashToken, newToken, pickName, safeDiscordName } from '../../lib/security.js';

const FAIL = 'Sign-in failed. Try again from the app.';

export async function GET(req: Request): Promise<Response> {
  const params = new URL(req.url).searchParams;
  const state = params.get('state') ?? '';
  const code = params.get('code');
  if (!/^[0-9a-f]{32}$/.test(state)) return html(page(FAIL, false), 400);
  await ensureSchema();
  const q = sql();

  // The state must match an unexpired pending login; claim it so a replay fails.
  const claimed = (await q`
    UPDATE logins SET status = 'processing'
    WHERE id = ${state} AND status = 'pending' AND expires_at > now()
    RETURNING device_id`) as { device_id: string }[];
  if (claimed.length === 0) return html(page(FAIL, false), 400);
  const deviceId = claimed[0].device_id;

  const deny = async (reason: string) => {
    await q`UPDATE logins SET status = 'denied', reason = ${reason} WHERE id = ${state}`;
  };

  if (!code) {
    await deny(params.get('error') === 'access_denied' ? 'cancelled' : 'error');
    return html(page(FAIL, false), 400);
  }

  try {
    const user = await exchangeCode(code, `${baseUrl()}/api/login/callback`);
    if (!user) {
      await deny('error');
      return html(page(FAIL, false), 400);
    }
    const name = pickName(null, user.globalName, user.username);
    if (!(await mayUse(user.id))) {
      // The wire reason stays no-role: the 1.1.0 and 1.2.0 apps understand it.
      await deny('no-role');
      await post('DISCORD_LOG_CHANNEL_ID', msgDeniedNotAllowed(user.id, safeDiscordName(name)), {
        label: ALLOW_BUTTON_LABEL,
        customId: allowButtonId(user.id),
      });
      return html(page('This account is not allowed yet. Ask the owner.', false));
    }

    await q`INSERT INTO users (discord_id, name) VALUES (${user.id}, ${name})
            ON CONFLICT (discord_id) DO UPDATE SET name = ${name}, last_seen = now()`;

    // The same device signing in again replaces its own row.
    await q`UPDATE devices SET revoked_at = now() WHERE discord_id = ${user.id} AND device_id = ${deviceId} AND revoked_at IS NULL`;

    const token = newToken();
    const hash = hashToken(token, env('TOKEN_PEPPER'));
    await q`INSERT INTO devices (discord_id, device_id, token_hash) VALUES (${user.id}, ${deviceId}, ${hash})`;
    // Cap in one statement after the insert: concurrent logins converge on the newest MAX_DEVICES.
    const evicted = (await q`UPDATE devices SET revoked_at = now()
      WHERE discord_id = ${user.id} AND revoked_at IS NULL AND id NOT IN (
        SELECT id FROM devices WHERE discord_id = ${user.id} AND revoked_at IS NULL
        ORDER BY last_used DESC, id DESC LIMIT ${MAX_DEVICES})
      RETURNING device_id`) as { device_id: string }[];
    await q`UPDATE logins SET status = 'ok', discord_id = ${user.id}, name = ${name}, token = ${token},
      expires_at = greatest(expires_at, now() + interval '2 minutes') WHERE id = ${state}`;

    const left = (await q`SELECT count(*)::int AS n FROM devices WHERE discord_id = ${user.id} AND revoked_at IS NULL`) as { n: number }[];
    const count = left[0]?.n ?? 1;
    if (evicted.length > 0) await post('DISCORD_LOG_CHANNEL_ID', msgRevoked(user.id));
    await post('DISCORD_LOG_CHANNEL_ID', msgLogin(user.id, count));
    return html(page('Signed in. You can go back to the app.', true));
  } catch {
    await deny('error').catch(() => {});
    return html(page(FAIL, false), 500);
  }
}
