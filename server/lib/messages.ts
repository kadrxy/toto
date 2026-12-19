import { trialName } from './trials.js';

const where = (trial: string, seed: string): string =>
  seed === '' ? `${trialName(trial)} (no seed)` : `${trialName(trial)} #${Math.round(Number(seed) / 1001)}`;

/** A code inside backticks: a backtick in it becomes an apostrophe. */
export const tick = (code: string): string => code.replace(/`/g, "'");

/** A Discord user mention. Posts send allowed_mentions parse [], so it links the user without a ping. */
export const mention = (id: string): string => (/^[0-9]{5,25}$/.test(id) ? `<@${id}>` : 'unknown user');

// #contributor is read by every member: English.
export const msgAdded = (id: string, trial: string, seed: string, code: string): string =>
  `${mention(id)} added a code: ${where(trial, seed)} -> \`${code}\``;

export const msgConflict = (id: string, trial: string, seed: string, code: string, existing: string): string =>
  `${mention(id)} sent a different code: ${where(trial, seed)} -> \`${code}\` (stored: \`${existing}\`)`;

export const msgWithdrew = (id: string, trial: string, seed: string, code?: string): string =>
  `${mention(id)} withdrew their code: ${where(trial, seed)}${code !== undefined ? ` -> \`${code}\`` : ''}`;

export const msgWithdrewAll = (id: string, count: number): string =>
  `${mention(id)} withdrew all their codes (${count})`;

export const msgVotedWrong = (id: string, trial: string, seed: string, code: string, up: number, down: number): string =>
  `${mention(id)} marked ${where(trial, seed)} -> \`${code}\` as wrong (up ${up}, down ${down})`;

// #log is read by the owner only: Turkish.
export const msgLogin = (id: string, count: number): string => `${mention(id)} giriş yaptı (${count}/2 cihaz)`;
export const msgDeniedNotAllowed = (id: string, name: string): string => `${mention(id)} (${name}) giriş denedi: izin yok`;
export const msgAllowed = (ownerId: string, id: string): string => `${mention(ownerId)} ${mention(id)} için izin verdi`;
export const msgDisallowed = (ownerId: string, id: string): string => `${mention(ownerId)} ${mention(id)} için izni aldı`;
export const msgRevoked = (id: string): string => `${mention(id)}: en eski cihazın oturumu kapatıldı`;
export const msgAutoDownload = (id: string, version: string): string => `${mention(id)} ${version} sürümünü otomatik indirdi`;
export const msgDownload = (id: string, version: string): string => `${mention(id)} ${version} sürümünü indirdi`;

/** The button under a denied login in #log. */
export const ALLOW_BUTTON_LABEL = 'İzin ver';

// Interaction answers are seen by the owner only (ephemeral): Turkish.
export const replyNotOwner = 'Bu komut sadece uygulama sahibine açık.';
export const replyAllowed = (id: string): string => `${mention(id)} için izin verildi`;
export const replyAlreadyAllowed = (id: string): string => `${mention(id)} zaten izinli`;
export const replyOwnerAlways = (id: string): string => `${mention(id)} uygulamanın sahibi, her zaman izinli`;
export const replyDisallowed = (id: string): string => `${mention(id)} için izin alındı`;
export const replyNotAllowedBefore = (id: string): string => `${mention(id)} zaten izinli değil`;
export const replyOwnerKept = 'Uygulama sahibinin izni alınamaz.';
export const replyUnknown = 'Bilinmeyen komut.';
export const replyFailed = 'Bir hata oldu. Tekrar dene.';
export const replyProfileSaved = (id: string): string => `${mention(id)} için profil kaydedildi`;
/** An allow answer when the command also carried a profile link. */
export const withProfile = (text: string): string => `${text}, profil kaydedildi`;
export const replyBadLink = 'Bağlantı geçersiz: outlasttrialsstats.com/@ad ya da outlasttrialsstats.com/profile/kimlik olmalı.';

const LIST_MAX = 1900;

/** The allowed users as mentions, one per line, cut at a whole line to at most 1900 characters. */
export function replyList(ids: string[]): string {
  if (ids.length === 0) return 'İzinli kimse yok.';
  let out = `İzinli kişiler (${ids.length}):`;
  for (const id of ids) {
    const line = `\n${mention(id)}`;
    if (out.length + line.length > LIST_MAX) break;
    out += line;
  }
  return out;
}
