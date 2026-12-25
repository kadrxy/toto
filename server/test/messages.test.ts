import { describe, expect, it } from 'vitest';
import * as commands from '../lib/commands.js';
import * as messages from '../lib/messages.js';
import {
  msgAdded,
  msgAllowed,
  msgAutoDownload,
  msgConflict,
  msgDisallowed,
  msgDownload,
  msgLogin,
  msgRevoked,
  msgVotedWrong,
  msgWithdrew,
  msgWithdrewAll,
} from '../lib/messages.js';
import { trialName } from '../lib/trials.js';

// The owner's rule: the Discord channels keep every message as it is today, byte for byte.
const A = '111111111111111111', B = '222222222222222222';

describe('channel messages', () => {
  it('every channel message keeps its exact text', () => {
    expect(msgLogin(A, 1)).toBe('<@111111111111111111> giriş yaptı (1/2 cihaz)');
    expect(msgAllowed(A, B)).toBe('<@111111111111111111> <@222222222222222222> için izin verdi');
    expect(msgDisallowed(A, B)).toBe('<@111111111111111111> <@222222222222222222> için izni aldı');
    expect(msgRevoked(A)).toBe('<@111111111111111111>: en eski cihazın oturumu kapatıldı');
    expect(msgAutoDownload(A, '2.1.0')).toBe('<@111111111111111111> 2.1.0 sürümünü otomatik indirdi');
    expect(msgDownload(A, '2.1.0')).toBe('<@111111111111111111> 2.1.0 sürümünü indirdi');
    const t = trialName('RES_MT01');
    expect(msgAdded(A, 'RES_MT01', '1001', '714')).toBe(`<@111111111111111111> added a code: ${t} #1 -> \`714\``);
    expect(msgConflict(A, 'RES_MT01', '', '1', '2')).toBe(`<@111111111111111111> sent a different code: ${t} (no seed) -> \`1\` (stored: \`2\`)`);
    expect(msgWithdrew(A, 'RES_MT01', '1001')).toBe(`<@111111111111111111> withdrew their code: ${t} #1`);
    expect(msgWithdrew(A, 'RES_MT01', '', 'X')).toBe(`<@111111111111111111> withdrew their code: ${t} (no seed) -> \`X\``);
    expect(msgWithdrewAll(A, 3)).toBe('<@111111111111111111> withdrew all their codes (3)');
    expect(msgVotedWrong(A, 'RES_MT01', '1001', '714', 2, 1)).toBe(`<@111111111111111111> marked ${t} #1 -> \`714\` as wrong (up 2, down 1)`);
  });

  it('the denied-login message and the allow button builder are gone', () => {
    expect('msgDeniedNotAllowed' in messages).toBe(false);
    expect('ALLOW_BUTTON_LABEL' in messages).toBe(false);
    expect('allowButtonId' in commands).toBe(false);
  });
});
