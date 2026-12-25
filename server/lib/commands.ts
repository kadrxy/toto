// The app's Discord commands, registered for user install by GET /api/health (bulk overwrite).

export const IZIN = 'izin';
export const SUB_ALLOW = 'ver';
export const SUB_REMOVE = 'al';
export const SUB_LIST = 'liste';
export const SUB_PROFILE = 'profil';
export const OPTION_USER = 'kişi';
export const OPTION_LINK = 'link';
export const USER_ALLOW = 'Katkı izni ver';
export const USER_REMOVE = 'Katkı iznini al';

/** Bump whenever COMMANDS changes: health re-registers when the stored version differs. */
export const COMMANDS_VERSION = '2.2.0-1';

// User install only (integration type 1); usable in guilds, the bot DM and private channels.
const INSTALL = { integration_types: [1], contexts: [0, 1, 2] };
const userOption = { type: 6, name: OPTION_USER, description: 'Kişi', required: true };
// An outlasttrialsstats.com profile link (checked by parseProfileLink; the longest valid one is under 100 characters).
const linkOption = (required: boolean) => ({ type: 3, name: OPTION_LINK, description: 'outlasttrialsstats.com profil bağlantısı', required, max_length: 200 });

export const COMMANDS = [
  {
    type: 1,
    name: IZIN,
    description: 'The Outlast Trials Overlay katkı izni',
    ...INSTALL,
    options: [
      { type: 1, name: SUB_ALLOW, description: 'Bir kişiye katkı izni ver', options: [userOption, linkOption(false)] },
      { type: 1, name: SUB_REMOVE, description: 'Bir kişinin katkı iznini al', options: [userOption] },
      { type: 1, name: SUB_LIST, description: 'Katkı izni olanları listele' },
      { type: 1, name: SUB_PROFILE, description: 'Bir kişinin Outlast profilini kaydet', options: [userOption, linkOption(true)] },
    ],
  },
  { type: 2, name: USER_ALLOW, ...INSTALL },
  { type: 2, name: USER_REMOVE, ...INSTALL },
];

const SNOWFLAKE = /^[0-9]{5,25}$/;
const ALLOW_BUTTON = /^allow:([0-9]{5,25})$/;

export const isSnowflake = (v: unknown): v is string => typeof v === 'string' && SNOWFLAKE.test(v);

/**
 * The user id of an `allow:<id>` custom id, or null: the `İzin ver` button that denied sign-ins posted in #log before 2.2.0.
 * Nothing posts it any more; an old one still grants the contributor permission.
 */
export function parseAllowButton(customId: unknown): string | null {
  if (typeof customId !== 'string') return null;
  const m = ALLOW_BUTTON.exec(customId);
  return m ? m[1] : null;
}
