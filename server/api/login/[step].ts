import { notFound } from '../../lib/http.js';
import { callbackGET, goGET, loginStep, pollGET, startPOST } from '../../lib/login.js';

// One function for /api/login/start, /go, /poll and /callback (Vercel's function limit); the paths stay as they were.

export async function GET(req: Request): Promise<Response> {
  const step = loginStep(new URL(req.url));
  if (step === 'go') return goGET(req);
  if (step === 'poll') return pollGET(req);
  if (step === 'callback') return callbackGET(req);
  return notFound();
}

export async function POST(req: Request): Promise<Response> {
  return loginStep(new URL(req.url)) === 'start' ? startPOST(req) : notFound();
}
