const DEVICE_RE = /^[A-Za-z0-9-]{8,64}$/;
const TRIAL_RE = /^[A-Za-z0-9_]{2,32}$/;
const SEED_RE = /^[1-9][0-9]{0,5}$/;

export interface Contribution {
  trial: string;
  seed: string;
  code: string;
}

export function validDevice(v: unknown): v is string {
  return typeof v === 'string' && DEVICE_RE.test(v);
}

/** A (trial, seed) key as a contribution carries it: the trial id pattern, a seed that is a multiple of 1001 up to 999999. */
export function validKey(trial: unknown, seed: unknown): boolean {
  if (typeof trial !== 'string' || typeof seed !== 'string') return false;
  if (!TRIAL_RE.test(trial) || !SEED_RE.test(seed)) return false;
  const n = Number(seed);
  return n > 0 && n <= 999999 && n % 1001 === 0;
}

/** A withdraw body: exactly `{trial, seed}` with a valid key, or exactly `{all: true}`; anything else is null. */
export type Withdrawal = { all: true } | { all: false; trial: string; seed: string };

export function validWithdrawal(v: unknown): Withdrawal | null {
  if (typeof v !== 'object' || v === null || Array.isArray(v)) return null;
  const keys = Object.keys(v).sort().join(',');
  const { trial, seed, all } = v as Record<string, unknown>;
  if (keys === 'all') return all === true ? { all: true } : null;
  if (keys === 'seed,trial' && validKey(trial, seed)) return { all: false, trial: trial as string, seed: seed as string };
  return null;
}

export function validContribution(v: unknown): Contribution | null {
  if (typeof v !== 'object' || v === null) return null;
  const { trial, seed, code } = v as Record<string, unknown>;
  if (typeof trial !== 'string' || typeof seed !== 'string' || typeof code !== 'string') return null;
  if (!validKey(trial, seed)) return null;
  if (code.length < 1 || code.length > 400 || code !== code.trim()) return null;
  // eslint-disable-next-line no-control-regex
  if (/[\u0000-\u001f\u007f-\u009f\u2028\u2029]|\p{Cf}/u.test(code)) return null;
  return { trial, seed, code };
}
