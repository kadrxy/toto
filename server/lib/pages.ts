import { escapeHtml } from './security.js';

export function page(message: string, ok: boolean): string {
  const color = ok ? '#7fd18b' : '#e06c6c';
  return `<!doctype html><html lang="en"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1"><title>The Outlast Trials Overlay</title></head><body style="margin:0;background:#0d0d0f;color:#eee;font-family:Segoe UI,Arial,sans-serif;display:flex;min-height:100vh;align-items:center;justify-content:center"><div style="text-align:center;padding:24px"><h1 style="font-size:22px;color:${color}">${escapeHtml(message)}</h1></div></body></html>`;
}
