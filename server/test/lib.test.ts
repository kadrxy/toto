import { describe, expect, it } from 'vitest';
import { codesVersion, judgeContribution, mergeCommunity, pickBaseEntries } from '../lib/community.js';
import { devicesToRevoke } from '../lib/devices.js';
import * as msg from '../lib/messages.js';
import { bearer, cleanName, escapeHtml, hashToken, newToken, pickName, randomHex128, safeDiscordName, versionFromTag } from '../lib/security.js';
import { envPresence, overallOk, REQUIRED_ENV } from '../lib/health.js';
import { trialName } from '../lib/trials.js';
import { validContribution, validDevice } from '../lib/validate.js';
import base from '../data/community.json' with { type: 'json' };

describe('validation', () => {
  it('device ids', () => {
    expect(validDevice('abcd-1234')).toBe(true);
    expect(validDevice('short')).toBe(false);
    expect(validDevice('has space 123')).toBe(false);
    expect(validDevice('a'.repeat(65))).toBe(false);
    expect(validDevice(5)).toBe(false);
  });
  it('contributions', () => {
    const ok = { trial: 'PF_Trial', seed: '8008', code: '4601' };
    expect(validContribution(ok)).toEqual(ok);
    expect(validContribution({ ...ok, seed: '8009' })).toBeNull();
    expect(validContribution({ ...ok, seed: '1002001' })).toBeNull();
    expect(validContribution({ ...ok, seed: '0' })).toBeNull();
    expect(validContribution({ ...ok, seed: '80x8' })).toBeNull();
    expect(validContribution({ ...ok, trial: 'a' })).toBeNull();
    expect(validContribution({ ...ok, trial: 'bad trial' })).toBeNull();
    expect(validContribution({ ...ok, code: '' })).toBeNull();
    expect(validContribution({ ...ok, code: 'a\nb' })).toBeNull();
    expect(validContribution({ ...ok, code: 'C03 J12 O22' })).not.toBeNull();
    expect(validContribution({ ...ok, code: ' 4601' })).toBeNull();
    expect(validContribution({ ...ok, code: '4601 ' })).toBeNull();
    expect(validContribution({ ...ok, trial: 'FPI_MT02', code: 'x'.repeat(400) })).not.toBeNull();
    expect(validContribution({ ...ok, code: 'x'.repeat(401) })).toBeNull();
    expect(validContribution({ ...ok, seed: '08008' })).toBeNull();
    expect(validContribution({ ...ok, code: '46\u202e01' })).toBeNull();
    expect(validContribution({ ...ok, code: '46\u200b01' })).toBeNull();
    expect(validContribution({ ...ok, code: '46\u202801' })).toBeNull();
    expect(validContribution(null)).toBeNull();
    expect(validContribution({ trial: 'PF_Trial', seed: 8008, code: '1' })).toBeNull();
  });
});

describe('device limit', () => {
  it('keeps two devices, revokes the oldest by last use', () => {
    const r = devicesToRevoke([{ id: 'a', lastUsed: 1 }, { id: 'b', lastUsed: 5 }], 'c');
    expect(r.revoke).toEqual(['a']);
    expect(r.oldestEvicted).toBe(true);
  });
  it('allows a second device without revoking', () => {
    const r = devicesToRevoke([{ id: 'a', lastUsed: 1 }], 'b');
    expect(r.revoke).toEqual([]);
    expect(r.oldestEvicted).toBe(false);
  });
  it('replaces the same device id', () => {
    const r = devicesToRevoke([{ id: 'a', lastUsed: 1 }, { id: 'b', lastUsed: 2 }], 'a');
    expect(r.revoke).toEqual(['a']);
    expect(r.sameDevice).toBe(true);
    expect(r.oldestEvicted).toBe(false);
  });
});

describe('community', () => {
  const e = (trial: string, seed: string, code: string) => ({ trial, seed, code });
  const a = (trial: string, seed: string, code: string, discord_id: string) => ({ trial, seed, code, discord_id });
  it('file wins on conflict, first contribution wins among contributions', () => {
    const m = mergeCommunity([e('PF_Trial', '1001', 'A')], [a('pf_trial', '1001', 'B', '11111'), a('PF_Trial', '2002', 'C', '22222'), a('PF_Trial', '2002', 'D', '33333')]);
    expect(m).toEqual([e('PF_Trial', '1001', 'A'), { ...e('PF_Trial', '2002', 'C'), discordId: '22222' }]);
  });
  it('version is 12 hex and changes with content', () => {
    const v = codesVersion([e('A_B', '1001', 'x')]);
    expect(v).toMatch(/^[0-9a-f]{12}$/);
    expect(codesVersion([e('A_B', '1001', 'y')])).not.toBe(v);
  });
  it('judges contributions case-insensitively', () => {
    const merged = [e('PF_Trial', '1001', 'abc')];
    expect(judgeContribution(merged, e('PF_Trial', '1001', 'ABC'))).toEqual({ status: 'same', entry: merged[0] });
    expect(judgeContribution(merged, e('PF_Trial', '1001', 'zzz'))).toEqual({ status: 'conflict', existing: 'abc' });
    expect(judgeContribution(merged, e('PF_Trial', '2002', 'zzz'))).toEqual({ status: 'added' });
  });
  it('reads the bundled community file', () => {
    const entries = pickBaseEntries(base);
    expect(entries.length).toBeGreaterThan(100);
    expect(Object.keys(entries[0]).sort()).toEqual(['code', 'seed', 'trial']);
  });
});

describe('messages', () => {
  it('uses trial names and #n', () => {
    expect(msg.msgAdded('123456789012345678', 'PF_Trial', '8008', '4601')).toBe('<@123456789012345678> added a code: Locksock The Warden #8 -> `4601`');
    expect(msg.msgConflict('123456789012345678', 'XX_Unknown', '1001', 'a', 'b')).toBe('<@123456789012345678> sent a different code: XX_Unknown #1 -> `a` (stored: `b`)');
    expect(msg.msgLogin('123456789012345678', 2)).toBe('<@123456789012345678> giriş yaptı (2/2 cihaz)');
    expect(msg.msgDeniedNotAllowed('123456789012345678', 'Ali')).toBe('<@123456789012345678> (Ali) giriş denedi: izin yok');
    expect(msg.msgAllowed('111111111111111111', '123456789012345678')).toBe('<@111111111111111111> <@123456789012345678> için izin verdi');
    expect(msg.msgDisallowed('111111111111111111', '123456789012345678')).toBe('<@111111111111111111> <@123456789012345678> için izni aldı');
    expect(msg.msgWithdrew('123456789012345678', 'PF_Trial', '8008')).toBe('<@123456789012345678> withdrew their code: Locksock The Warden #8');
    expect(msg.msgWithdrewAll('123456789012345678', 3)).toBe('<@123456789012345678> withdrew all their codes (3)');
    expect(msg.msgVotedWrong('123456789012345678', 'PF_Trial', '8008', '4601', 2, 3)).toBe('<@123456789012345678> marked Locksock The Warden #8 -> `4601` as wrong (up 2, down 3)');
    expect(msg.msgRevoked('123456789012345678')).toBe('<@123456789012345678>: en eski cihazın oturumu kapatıldı');
    expect(msg.msgDownload('123456789012345678', '1.1.0')).toBe('<@123456789012345678> 1.1.0 sürümünü indirdi');
    expect(msg.mention('<@everyone>')).toBe('unknown user');
  });
  it('trial name lookup is case-insensitive', () => {
    expect(trialName('rES_mt01')).toBe('Solve The Murder');
    expect(trialName('NOPE')).toBe('NOPE');
  });
});

describe('security helpers', () => {
  it('ids and tokens are random and well-formed', () => {
    expect(randomHex128()).toMatch(/^[0-9a-f]{32}$/);
    expect(randomHex128()).not.toBe(randomHex128());
    expect(newToken()).toMatch(/^[A-Za-z0-9_-]{43}$/);
  });
  it('token hash depends on pepper', () => {
    expect(hashToken('t', 'p1')).toMatch(/^[0-9a-f]{64}$/);
    expect(hashToken('t', 'p1')).not.toBe(hashToken('t', 'p2'));
  });
  it('escapes html', () => {
    expect(escapeHtml('<img src=x onerror="a">&\'')).toBe('&lt;img src=x onerror=&quot;a&quot;&gt;&amp;&#39;');
  });
  it('bearer parsing', () => {
    expect(bearer('Bearer ' + 'a'.repeat(43))).toBe('a'.repeat(43));
    expect(bearer('Basic abc')).toBeNull();
    expect(bearer(null)).toBeNull();
  });
  it('name priority and discord-safe names', () => {
    expect(pickName('Nick', 'Global', 'user')).toBe('Nick');
    expect(pickName(null, 'Global', 'user')).toBe('Global');
    expect(pickName('', '', 'user')).toBe('user');
    expect(pickName(null, 'A\u202eB\u200bC\u0007', 'user')).toBe('ABC');
    expect(pickName(null, '\u200b\u2066 \u0000', 'user')).toBe('user');
    expect(pickName(null, null, '\u200f')).toBe('bilinmeyen');
    expect(pickName('x'.repeat(70), null, null)).toBe('x'.repeat(64));
    expect(cleanName(' 😀'.repeat(40), 32)).toBe(Array.from(' 😀'.repeat(40).trim()).slice(0, 32).join('').trim());
    expect(cleanName('a\ufeffb\u00adc', 32)).toBe('abc');
    expect(cleanName('Kad\u2028rxy\u2029 620\r\nkm/h', 32)).toBe('Kadrxy 620km/h');
    expect(pickName(null, '\u2028\u2029', 'user')).toBe('user');
    expect(cleanName(5, 32)).toBe('');
    expect(safeDiscordName('**@everyone** `x`')).toBe('everyone x');
    expect(safeDiscordName('[Giris](https://evil.example)')).toBe('Girishttps://evil.example');
    expect(safeDiscordName('# BIG <x>')).toBe(' BIG x');
  });
  it('version from tag', () => {
    expect(versionFromTag('v1.2.3')).toBe('1.2.3');
    expect(versionFromTag('1.2.3')).toBe('1.2.3');
    expect(versionFromTag('v1.02.0')).toBe('1.2.0');
    expect(versionFromTag('v01.2.003')).toBe('1.2.3');
    expect(versionFromTag('v1.2')).toBeNull();
    expect(versionFromTag('latest')).toBeNull();
  });
});

describe('health helpers', () => {
  it('env presence reports booleans only', () => {
    const m = envPresence({ DATABASE_URL: 'postgres://secret', TOKEN_PEPPER: '', GITHUB_REPO: undefined });
    expect(Object.keys(m)).toEqual([...REQUIRED_ENV]);
    expect(m.DATABASE_URL).toBe(true);
    expect(m.TOKEN_PEPPER).toBe(false);
    expect(m.GITHUB_REPO).toBe(false);
    expect(Object.values(m).every((v) => typeof v === 'boolean')).toBe(true);
    expect(REQUIRED_ENV.length).toBe(11);
    expect(REQUIRED_ENV).toContain('DISCORD_PUBLIC_KEY');
    expect(REQUIRED_ENV).not.toContain('DISCORD_GUILD_ID');
    expect(REQUIRED_ENV).not.toContain('DISCORD_ROLE_ID');
  });
  it('overall ok needs every variable and every check', () => {
    const all = envPresence(Object.fromEntries(REQUIRED_ENV.map((n) => [n, 'x'])));
    expect(overallOk(all, ['ok', 'ok', 'ok', 'ok'])).toBe(true);
    expect(overallOk(all, ['ok', 'error', 'ok', 'ok'])).toBe(false);
    expect(overallOk(all, ['ok', 'missing', 'ok', 'ok'])).toBe(false);
    expect(overallOk({ ...all, TOKEN_PEPPER: false }, ['ok', 'ok', 'ok', 'ok'])).toBe(false);
  });
});
