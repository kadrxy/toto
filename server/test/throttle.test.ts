import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { fakeSql } from './fake-sql.js';
import { fakeHits } from './fake-hits.js';

vi.mock('../lib/db.js', () => ({ ensureSchema: vi.fn(async () => {}), sql: vi.fn() }));

import { sql } from '../lib/db.js';
import { DOWNLOAD, DOWNLOADS_PER_HOUR, LAST_CHUNKS_PER_HOUR, UPDATE_READ, UPDATE_READS_PER_HOUR, WINDOW_MS, lastChunk, throttle } from '../lib/throttle.js';

const A = '123456789012345678';
const B = '223456789012345678';
// 10:15:00 UTC: the window is 10:00-11:00.
const AT = Date.UTC(2026, 11, 23, 10, 15, 0);

let hits: ReturnType<typeof fakeHits>;
let fake: ReturnType<typeof fakeSql>;

beforeEach(() => {
  vi.useFakeTimers({ toFake: ['Date'] });
  vi.setSystemTime(AT);
  hits = fakeHits();
  fake = fakeSql((text, values) => hits.handler(text, values) ?? []);
  vi.mocked(sql).mockReturnValue(fake.q);
});
afterEach(() => vi.useRealTimers());

describe('throttle', () => {
  it('the limits are the ruled ones, in one-hour windows', () => {
    expect(WINDOW_MS).toBe(3_600_000);
    expect(DOWNLOADS_PER_HOUR).toBe(5);
    expect(UPDATE_READS_PER_HOUR).toBe(200);
    expect(LAST_CHUNKS_PER_HOUR).toBe(5);
    expect(DOWNLOAD).toEqual({ bucket: 'download', max: 5 });
    expect(UPDATE_READ).toEqual({ bucket: 'update', max: 200 });
    expect(lastChunk('2.2.0')).toEqual({ bucket: 'update-last:2.2.0', max: 5 });
  });

  it('one upsert per hit: drops the user\'s earlier windows and counts this one', async () => {
    expect(await throttle(A, DOWNLOAD)).toBeNull();
    expect(fake.calls).toHaveLength(1);
    const { text, values } = fake.calls[0];
    expect(text).toBe(
      'WITH gone AS (DELETE FROM rate_hits WHERE discord_id = $ AND window_start < $::timestamptz) ' +
        'INSERT INTO rate_hits (discord_id, bucket, window_start, hits) VALUES ($, $, $::timestamptz, 1) ' +
        'ON CONFLICT (discord_id, bucket, window_start) DO UPDATE SET hits = rate_hits.hits + 1 RETURNING hits',
    );
    const window = new Date(Date.UTC(2026, 11, 23, 10, 0, 0)).toISOString();
    expect(values).toEqual([A, window, A, 'download', window]);
  });

  it('up to the limit goes on; the next hit is 429 with the usual error shape and Retry-After to the window end', async () => {
    for (let n = 0; n < 5; n++) expect(await throttle(A, DOWNLOAD)).toBeNull();
    const res = await throttle(A, DOWNLOAD);
    expect(res?.status).toBe(429);
    expect(await res!.json()).toEqual({ ok: false, reason: 'limit' });
    expect(res!.headers.get('content-type')).toBe('application/json; charset=utf-8');
    expect(res!.headers.get('cache-control')).toBe('no-store');
    // 10:15:00 -> 11:00:00.
    expect(res!.headers.get('retry-after')).toBe('2700');
    // Still refused while the window lasts.
    vi.setSystemTime(Date.UTC(2026, 11, 23, 10, 59, 59, 500));
    const late = await throttle(A, DOWNLOAD);
    expect(late?.status).toBe(429);
    expect(late!.headers.get('retry-after')).toBe('1');
  });

  it('the window resets on the hour, and the earlier window\'s rows go', async () => {
    for (let n = 0; n < 6; n++) await throttle(A, DOWNLOAD);
    expect(await throttle(A, DOWNLOAD)).not.toBeNull();
    vi.setSystemTime(Date.UTC(2026, 11, 23, 11, 0, 0));
    expect(await throttle(A, DOWNLOAD)).toBeNull();
    expect([...hits.rows.keys()].map((k) => JSON.parse(k)[2])).toEqual([new Date(Date.UTC(2026, 11, 23, 11, 0, 0)).toISOString()]);
  });

  it('another user and another bucket count on their own', async () => {
    for (let n = 0; n < 6; n++) await throttle(A, DOWNLOAD);
    expect(await throttle(A, DOWNLOAD)).not.toBeNull();
    expect(await throttle(B, DOWNLOAD)).toBeNull();
    expect(await throttle(A, UPDATE_READ)).toBeNull();
    for (let n = 0; n < 5; n++) expect(await throttle(A, lastChunk('2.2.0'))).toBeNull();
    expect(await throttle(A, lastChunk('2.2.0'))).not.toBeNull();
    expect(await throttle(A, lastChunk('2.2.1'))).toBeNull();
  });
});
