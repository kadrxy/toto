import { env } from './env.js';
import { versionFromTag } from './security.js';

export interface Release {
  version: string;
  notes: string;
  assetId: number;
  size: number;
  sha256: string | null;
  sigAssetId: number | null;
}

/** "sha256:<64 hex>" to the lowercased hex, or null. */
export function parseDigest(d: unknown): string | null {
  if (typeof d !== 'string') return null;
  const m = /^sha256:([0-9a-fA-F]{64})$/.exec(d);
  return m ? m[1].toLowerCase() : null;
}

let cached: { at: number; value: Release | null } | null = null;

const headers = (accept: string) => ({
  authorization: `Bearer ${env('GITHUB_TOKEN')}`,
  accept,
  'x-github-api-version': '2022-11-28',
  'user-agent': 'TrialsOverlayServer',
});

export async function latestRelease(): Promise<Release | null> {
  if (cached && Date.now() - cached.at < 300_000) return cached.value;
  try {
    const res = await fetch(`https://api.github.com/repos/${env('GITHUB_REPO')}/releases/latest`, { headers: headers('application/vnd.github+json'), signal: AbortSignal.timeout(5000) });
    if (!res.ok) return cached?.value ?? null;
    const r = (await res.json()) as { tag_name?: string; body?: string; assets?: { id: number; name: string; size?: number; digest?: string | null }[] };
    const version = versionFromTag(r.tag_name);
    const asset = r.assets?.find((a) => a.name === 'TrialsOverlay.zip');
    const sigAsset = r.assets?.find((a) => a.name === 'TrialsOverlay.zip.sig');
    const value = version && asset ? { version, notes: typeof r.body === 'string' ? r.body.slice(0, 2000) : '', assetId: asset.id, size: typeof asset.size === 'number' ? asset.size : 0, sha256: parseDigest(asset.digest), sigAssetId: sigAsset ? sigAsset.id : null } : null;
    cached = { at: Date.now(), value };
    return value;
  } catch {
    return cached?.value ?? null;
  }
}

/** GitHub's short-lived asset link (the Location header), or null. */
export async function assetLink(assetId: number): Promise<string | null> {
  try {
    const res = await fetch(`https://api.github.com/repos/${env('GITHUB_REPO')}/releases/assets/${assetId}`, {
      headers: headers('application/octet-stream'),
      redirect: 'manual',
      signal: AbortSignal.timeout(5000),
    });
    const loc = res.headers.get('location');
    return loc && loc.startsWith('https://') ? loc : null;
  } catch {
    return null;
  }
}

/** One byte range of a release asset (start..end inclusive); null unless GitHub answers 206 with exactly that many bytes. */
export async function assetRange(assetId: number, start: number, end: number): Promise<Uint8Array<ArrayBuffer> | null> {
  const link = await assetLink(assetId);
  if (!link) return null;
  try {
    // The link is signed and on another host: no authorization header.
    const res = await fetch(link, { headers: { range: `bytes=${start}-${end}` }, signal: AbortSignal.timeout(30_000) });
    if (res.status !== 206) return null;
    const body = new Uint8Array(await res.arrayBuffer());
    return body.length === end - start + 1 ? body : null;
  } catch {
    return null;
  }
}

/** The release signature: the text of the sig asset, trimmed, only when it is base64 of exactly 64 bytes (at most 1 KiB read); else null. */
export async function assetSignature(assetId: number): Promise<string | null> {
  const link = await assetLink(assetId);
  if (!link) return null;
  try {
    // The link is signed and on another host: no authorization header.
    const res = await fetch(link, { signal: AbortSignal.timeout(5000) });
    if (res.status !== 200) return null;
    const body = new Uint8Array(await res.arrayBuffer());
    if (body.length > 1024) return null;
    const text = new TextDecoder().decode(body).trim();
    if (!/^[A-Za-z0-9+/]{86}==$/.test(text)) return null;
    return Buffer.from(text, 'base64').length === 64 ? text : null;
  } catch {
    return null;
  }
}
