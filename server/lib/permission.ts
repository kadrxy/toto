import type { AuthUser } from './auth.js';
import { ownerId } from './discord.js';
import { json } from './http.js';

/**
 * The contributor permission: writing to the community data (a new code, a confirm, a vote, a withdraw). A row in
 * `allowed` gives it; the app owner always has it (asked only when there is no row). A failed owner lookup is not the owner.
 */
export async function mayContribute(user: AuthUser): Promise<boolean> {
  if (user.allowed) return true;
  try {
    return user.id === (await ownerId());
  } catch {
    return false;
  }
}

/** The answer to a write by someone without the contributor permission. */
export const notContributor = (): Response => json({ ok: false, reason: 'not-contributor' }, 403);
