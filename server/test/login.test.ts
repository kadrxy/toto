import { beforeEach, describe, expect, it, vi } from 'vitest';

// The step handlers have their own tests (callback.test.ts and the app's sign-in); here only the routing runs.
vi.mock('../lib/login.js', async (importOriginal) => ({
  ...(await importOriginal<typeof import('../lib/login.js')>()),
  startPOST: vi.fn(async () => new Response('start')),
  goGET: vi.fn(async () => new Response('go')),
  pollGET: vi.fn(async () => new Response('poll')),
  callbackGET: vi.fn(async () => new Response('callback')),
}));

import { GET, POST } from '../api/login/[step].js';
import { callbackGET, goGET, loginStep, pollGET, startPOST } from '../lib/login.js';

const ID = 'ab'.repeat(16);
const handlers = [startPOST, goGET, pollGET, callbackGET];
const at = (path: string, method = 'GET') => new Request(`https://srv.test${path}`, { method, ...(method === 'POST' ? { body: '{}' } : {}) });
const called = () => handlers.map((h) => vi.mocked(h).mock.calls.length);

beforeEach(() => vi.clearAllMocks());

describe('one login function', () => {
  it('each step reaches its handler under its own path: POST start; GET go, poll, callback', async () => {
    const cases: [string, string, (req: Request) => Promise<Response>, typeof GET, string][] = [
      ['POST', '/api/login/start', startPOST, POST, 'start'],
      ['GET', `/api/login/go?id=${ID}`, goGET, GET, 'go'],
      ['GET', `/api/login/poll?id=${ID}`, pollGET, GET, 'poll'],
      ['GET', `/api/login/callback?state=${ID}&code=c`, callbackGET, GET, 'callback'],
    ];
    for (const [method, path, handler, route, text] of cases) {
      vi.clearAllMocks();
      const req = at(path, method);
      const res = await route(req);
      expect(await res.text(), path).toBe(text);
      expect(handler).toHaveBeenCalledTimes(1);
      // The very request goes on, query and body untouched.
      expect(vi.mocked(handler).mock.calls[0][0]).toBe(req);
      expect(called().reduce((a, b) => a + b, 0)).toBe(1);
    }
  });

  it('the step comes from ?step= when the last segment is not a step', async () => {
    expect(loginStep(new URL('https://x/api/login/[step]?step=poll'))).toBe('poll');
    expect(loginStep(new URL('https://x/api/login/%5Bstep%5D?step=callback&state=1'))).toBe('callback');
    expect(loginStep(new URL('https://x/api/login/poll'))).toBe('poll');
    // The path wins over the query; neither one a step is null.
    expect(loginStep(new URL('https://x/api/login/go?step=poll'))).toBe('go');
    expect(loginStep(new URL('https://x/api/login/nope'))).toBeNull();
    expect(loginStep(new URL('https://x/api/login/[step]?step=nope'))).toBeNull();
    expect(loginStep(new URL('https://x/api/login/[step]?step=Poll'))).toBeNull();
    expect(loginStep(new URL('https://x/api/login/'))).toBeNull();
    expect(loginStep(new URL('https://x/api/login/[step]?step=toString'))).toBeNull();
    // The query is read only under the dynamic segment's own name: [step] or %5Bstep%5D, nothing broader.
    for (const path of ['/api/login/', '/api/login', '/api/login/nope', '/api/login/step', '/api/login/[STEP]', '/api/login/[other]', '/api/login/x%5Bstep%5D', '/api/login/[step]/', '/api/login/poll2']) {
      expect(loginStep(new URL(`https://x${path}?step=poll`)), path).toBeNull();
    }
    expect(loginStep(new URL('https://x/api/login/%5bstep%5d?step=poll'))).toBe('poll');

    await GET(at(`/api/login/[step]?step=poll&id=${ID}`));
    expect(pollGET).toHaveBeenCalledTimes(1);
    await POST(at('/api/login/[step]?step=start', 'POST'));
    expect(startPOST).toHaveBeenCalledTimes(1);
  });

  it('an unknown step, no step or a wrong method is notFound()', async () => {
    const cases: [typeof GET, Request][] = [
      [GET, at('/api/login/start')],
      [POST, at(`/api/login/poll?id=${ID}`, 'POST')],
      [POST, at(`/api/login/go?id=${ID}`, 'POST')],
      [POST, at(`/api/login/callback?state=${ID}`, 'POST')],
      [GET, at('/api/login/nope')],
      [POST, at('/api/login/nope', 'POST')],
      [GET, at('/api/login/')],
      [GET, at('/api/login/[step]')],
      [GET, at('/api/login/[step]?step=start')],
      [GET, at('/api/login/[step]?step=other')],
    ];
    for (const [route, req] of cases) {
      const res = await route(req);
      expect(res.status, req.url).toBe(404);
      expect(await res.text()).toBe('Not Found');
      expect(res.headers.get('content-type')).toBe('text/plain; charset=utf-8');
      expect(res.headers.get('cache-control')).toBe('no-store');
    }
    expect(called()).toEqual([0, 0, 0, 0]);
  });
});
