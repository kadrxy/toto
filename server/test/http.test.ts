import { describe, expect, it } from 'vitest';
import { notFound, readJson } from '../lib/http.js';

/** A POST whose JSON body is exactly `bytes` long (ASCII, so characters and bytes agree). */
const bodyOf = (bytes: number): string => {
  const shell = JSON.stringify({ a: '' });
  return JSON.stringify({ a: 'x'.repeat(bytes - shell.length) });
};
const post = (body: string, headers: Record<string, string> = {}) =>
  new Request('https://x.test/api/session', { method: 'POST', body, headers });

describe('http helpers', () => {
  it('notFound() is a bare 404', async () => {
    const res = notFound();
    expect(res.status).toBe(404);
    expect(await res.text()).toBe('Not Found');
    expect(res.headers.get('content-type')).toBe('text/plain; charset=utf-8');
    expect(res.headers.get('cache-control')).toBe('no-store');
    expect([...res.headers.keys()].sort()).toEqual(['cache-control', 'content-type']);
  });

  it('readJson reads up to maxBytes (default 8 KiB)', async () => {
    expect(bodyOf(8192)).toHaveLength(8192);
    expect(await readJson(post(bodyOf(8192)))).toEqual({ a: 'x'.repeat(8192 - 8) });
    expect(await readJson(post(bodyOf(8193)))).toBeNull();
    expect(await readJson(post(bodyOf(16384)), 16 * 1024)).not.toBeNull();
    expect(await readJson(post(bodyOf(16385)), 16 * 1024)).toBeNull();
    // A content-length over the limit is refused before the body is read.
    const big = post('{}', { 'content-length': '8193' });
    expect(await readJson(big)).toBeNull();
    expect(big.bodyUsed).toBe(false);
  });

  it('readJson counts bytes, not characters', async () => {
    // 2732 two-byte characters are a 5472-byte body; 2732 three-byte ones are 8204 bytes in only 2740 characters.
    expect(await readJson(post(JSON.stringify({ a: 'ş'.repeat(2732) })))).toEqual({ a: 'ş'.repeat(2732) });
    expect(await readJson(post(JSON.stringify({ a: '€'.repeat(2732) })))).toBeNull();
  });

  it('readJson gives null for an empty or invalid body', async () => {
    expect(await readJson(post(''))).toBeNull();
    expect(await readJson(post('{'))).toBeNull();
    expect(await readJson(post('not json'))).toBeNull();
  });
});
