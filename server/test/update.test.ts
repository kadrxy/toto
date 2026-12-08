import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';

vi.mock('../lib/auth.js', () => ({ authenticate: vi.fn() }));
vi.mock('../lib/discord.js', () => ({ post: vi.fn(async () => {}) }));
vi.mock('../lib/github.js', async (orig) => ({ ...(await orig<typeof import('../lib/github.js')>()), latestRelease: vi.fn(), assetRange: vi.fn(), assetSignature: vi.fn() }));

import { GET } from '../api/update.js';
import { authenticate } from '../lib/auth.js';
import { post } from '../lib/discord.js';
import { assetRange, assetSignature, latestRelease, parseDigest } from '../lib/github.js';
import { msgAutoDownload } from '../lib/messages.js';

const SIG = Buffer.alloc(64, 7).toString('base64');
const MIB4 = 4 * 1024 * 1024;
const SHA = 'a'.repeat(64);
const rel = (size: number) => ({ version: '1.2.0', notes: '', assetId: 7, size, sha256: SHA, sigAssetId: 8 });
const req = (q = '') => new Request(`https://x.test/api/update${q}`);

beforeEach(() => {
  vi.mocked(authenticate).mockResolvedValue({ ok: true, user: { id: '123456789012345678', name: 'n' } });
  vi.mocked(latestRelease).mockResolvedValue(rel(MIB4 * 2 + 10));
  vi.mocked(assetRange).mockResolvedValue(new Uint8Array([1, 2, 3]));
  vi.mocked(assetSignature).mockResolvedValue(SIG);
  vi.mocked(post).mockClear();
});

describe('digest parsing', () => {
  it('accepts sha256 and lowercases', () => {
    expect(parseDigest('sha256:' + 'AB'.repeat(32))).toBe('ab'.repeat(32));
  });
  it('rejects the rest', () => {
    for (const d of [undefined, null, 5, '', 'sha1:' + 'a'.repeat(40), 'sha256:abc', 'sha256:' + 'g'.repeat(64), 'sha256:' + 'a'.repeat(65)]) expect(parseDigest(d)).toBeNull();
  });
});

describe('GET /api/update', () => {
  it('unauthenticated gets the auth 401', async () => {
    const response = new Response('{"ok":false,"reason":"signed-out"}', { status: 401 });
    vi.mocked(authenticate).mockResolvedValue({ ok: false, response });
    expect((await GET(req())).status).toBe(401);
    expect(assetRange).not.toHaveBeenCalled();
  });
  it('info', async () => {
    const res = await GET(req());
    expect(res.status).toBe(200);
    expect(await res.json()).toEqual({ version: '1.2.0', size: MIB4 * 2 + 10, sha256: SHA, sig: SIG, chunkSize: MIB4, chunks: 3 });
  });
  it('exact multiple of the chunk size', async () => {
    vi.mocked(latestRelease).mockResolvedValue(rel(MIB4 * 2));
    expect(((await (await GET(req())).json()) as { chunks: number }).chunks).toBe(2);
  });
  it('404 without release or digest', async () => {
    vi.mocked(latestRelease).mockResolvedValue(null);
    let res = await GET(req());
    expect(res.status).toBe(404);
    expect(await res.json()).toEqual({ ok: false, reason: 'none' });
    vi.mocked(latestRelease).mockResolvedValue({ ...rel(5), sha256: null });
    res = await GET(req());
    expect(res.status).toBe(404);
  });
  it('404 without a valid signature', async () => {
    vi.mocked(assetSignature).mockResolvedValue(null);
    let res = await GET(req());
    expect(res.status).toBe(404);
    expect(await res.json()).toEqual({ ok: false, reason: 'none' });
    vi.mocked(latestRelease).mockResolvedValue({ ...rel(5), sigAssetId: null });
    res = await GET(req());
    expect(res.status).toBe(404);
    expect(await res.json()).toEqual({ ok: false, reason: 'none' });
  });
  it('stale version is 409', async () => {
    const res = await GET(req('?v=1.1.0&i=0'));
    expect(res.status).toBe(409);
    expect(await res.json()).toEqual({ ok: false, reason: 'stale' });
  });
  it('bad index or lone parameter is 400', async () => {
    for (const q of ['?v=1.2.0&i=3', '?v=1.2.0&i=-1', '?v=1.2.0&i=1000', '?v=1.2.0&i=a', '?v=1.2.0&i=', '?v=1.2.0', '?i=0']) {
      const res = await GET(req(q));
      expect(res.status, q).toBe(400);
      expect(await res.json()).toEqual({ ok: false, reason: 'bad-request' });
    }
    expect(assetRange).not.toHaveBeenCalled();
  });
  it('chunk math, last chunk is shorter', async () => {
    await GET(req('?v=1.2.0&i=1'));
    expect(assetRange).toHaveBeenLastCalledWith(7, MIB4, MIB4 * 2 - 1);
    await GET(req('?v=1.2.0&i=2'));
    expect(assetRange).toHaveBeenLastCalledWith(7, MIB4 * 2, MIB4 * 2 + 9);
  });
  it('serves the bytes with the right headers', async () => {
    const res = await GET(req('?v=1.2.0&i=1'));
    expect(res.status).toBe(200);
    expect(res.headers.get('content-type')).toBe('application/octet-stream');
    expect(res.headers.get('cache-control')).toBe('no-store');
    expect([...new Uint8Array(await res.arrayBuffer())]).toEqual([1, 2, 3]);
  });
  it('range failure is 502', async () => {
    vi.mocked(assetRange).mockResolvedValue(null);
    const res = await GET(req('?v=1.2.0&i=0'));
    expect(res.status).toBe(502);
    expect(await res.json()).toEqual({ ok: false, reason: 'error' });
    expect(post).not.toHaveBeenCalled();
  });
  it('logs only on the last chunk', async () => {
    await GET(req('?v=1.2.0&i=0'));
    await GET(req('?v=1.2.0&i=1'));
    expect(post).not.toHaveBeenCalled();
    await GET(req('?v=1.2.0&i=2'));
    expect(post).toHaveBeenCalledWith('DISCORD_LOG_CHANNEL_ID', msgAutoDownload('123456789012345678', '1.2.0'));
  });
  it('message text', () => {
    expect(msgAutoDownload('123456789012345678', '1.2.0')).toBe('<@123456789012345678> 1.2.0 sürümünü otomatik indirdi');
  });
});

describe('assetRange', () => {
  afterEach(() => vi.unstubAllGlobals());
  async function run(status: number, len: number, expected = 4) {
    const real = await vi.importActual<typeof import('../lib/github.js')>('../lib/github.js');
    vi.stubEnv('GITHUB_TOKEN', 't');
    vi.stubEnv('GITHUB_REPO', 'o/r');
    const f = vi.fn(async (url: string | URL) =>
      String(url).startsWith('https://api.github.com')
        ? new Response(null, { status: 302, headers: { location: 'https://signed.example/a' } })
        : new Response(new Uint8Array(len), { status }),
    );
    vi.stubGlobal('fetch', f);
    return { out: await real.assetRange(7, 10, 10 + expected - 1), f };
  }
  it('sends Range and no authorization to the signed link', async () => {
    const { out, f } = await run(206, 4);
    expect(out?.length).toBe(4);
    const [url, init] = f.mock.calls[1] as unknown as [string, RequestInit];
    expect(url).toBe('https://signed.example/a');
    const h = new Headers(init.headers);
    expect(h.get('range')).toBe('bytes=10-13');
    expect(h.has('authorization')).toBe(false);
  });
  it('non-206 is null', async () => expect((await run(200, 4)).out).toBeNull());
  it('wrong length is null', async () => expect((await run(206, 3)).out).toBeNull());
});

describe('assetSignature', () => {
  afterEach(() => vi.unstubAllGlobals());
  const good = Buffer.alloc(64, 9).toString('base64');
  async function run(body: string, status = 200, api = 302) {
    const real = await vi.importActual<typeof import('../lib/github.js')>('../lib/github.js');
    vi.stubEnv('GITHUB_TOKEN', 't');
    vi.stubEnv('GITHUB_REPO', 'o/r');
    const f = vi.fn(async (url: string | URL) =>
      String(url).startsWith('https://api.github.com')
        ? new Response(null, api === 302 ? { status: 302, headers: { location: 'https://signed.example/s' } } : { status: api })
        : new Response(body, { status }),
    );
    vi.stubGlobal('fetch', f);
    return { out: await real.assetSignature(8), f };
  }
  it('returns the trimmed signature and sends no authorization to the signed link', async () => {
    const { out, f } = await run(good + '\n');
    expect(out).toBe(good);
    const [api, apiInit] = f.mock.calls[0] as unknown as [string, RequestInit];
    expect(api).toContain('/releases/assets/8');
    expect((apiInit.headers as Record<string, string>).authorization).toBe('Bearer t');
    const [url, init] = f.mock.calls[1] as unknown as [string, RequestInit | undefined];
    expect(url).toBe('https://signed.example/s');
    expect(JSON.stringify(init?.headers ?? {}).toLowerCase()).not.toContain('authorization');
  });
  it('rejects bad base64, wrong length and too large', async () => {
    expect((await run('not base64!')).out).toBeNull();
    expect((await run(Buffer.alloc(63, 1).toString('base64'))).out).toBeNull();
    expect((await run(Buffer.alloc(65, 1).toString('base64'))).out).toBeNull();
    expect((await run(good + ' '.repeat(2000))).out).toBeNull();
    expect((await run('')).out).toBeNull();
  });
  it('null when the fetch fails', async () => {
    expect((await run(good, 500)).out).toBeNull();
    expect((await run(good, 200, 404)).out).toBeNull();
  });
});
