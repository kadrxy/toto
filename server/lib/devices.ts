export interface ActiveDevice {
  id: string; // device id
  lastUsed: number; // epoch ms
}

export const MAX_DEVICES = 2;

/**
 * Decide which active devices to revoke when `newDevice` signs in.
 * A row for the same device id is replaced; then the oldest by last use go until at most MAX_DEVICES - 1 remain.
 */
export function devicesToRevoke(active: ActiveDevice[], newDevice: string): { revoke: string[]; sameDevice: boolean; oldestEvicted: boolean } {
  const same = active.filter((d) => d.id === newDevice).map((d) => d.id);
  const others = active.filter((d) => d.id !== newDevice).sort((a, b) => b.lastUsed - a.lastUsed); // newest first
  const keep = others.slice(0, MAX_DEVICES - 1);
  const evicted = others.slice(MAX_DEVICES - 1).map((d) => d.id);
  return { revoke: [...same, ...evicted], sameDevice: same.length > 0, oldestEvicted: evicted.length > 0 };
}
