export const REQUIRED_ENV = [
  'DATABASE_URL',
  'DISCORD_CLIENT_ID',
  'DISCORD_CLIENT_SECRET',
  'DISCORD_BOT_TOKEN',
  'DISCORD_PUBLIC_KEY',
  'DISCORD_LOG_CHANNEL_ID',
  'DISCORD_CONTRIB_CHANNEL_ID',
  'GITHUB_TOKEN',
  'GITHUB_REPO',
  'PUBLIC_BASE_URL',
  'TOKEN_PEPPER',
] as const;

export type Check = 'ok' | 'error' | 'missing';

/** Command registration: ok (the stored command-set version is current), pending (cannot try yet), error (tried, failed). */
export type CommandsCheck = 'ok' | 'pending' | 'error';

/** One boolean per required variable: set and non-empty. Never the value. */
export function envPresence(source: Record<string, string | undefined>): Record<string, boolean> {
  const out: Record<string, boolean> = {};
  for (const name of REQUIRED_ENV) out[name] = typeof source[name] === 'string' && source[name] !== '';
  return out;
}

/** ok only when every variable is set and every check is ok. */
export function overallOk(env: Record<string, boolean>, checks: Check[]): boolean {
  return Object.values(env).every(Boolean) && checks.every((c) => c === 'ok');
}
