/**
 * The roadmap's first items, put in once: `ensureSchema` adds them while no note was ever stored. From then on the notes in
 * the database are the only ones (edited in the app), so changing this list changes nothing that is already live.
 */
export const FIRST_ROADMAP = [
  {
    state: 'doing',
    title: 'Performans iyileştirmeleri',
    title_en: 'Performance improvements',
    text_tr: 'Daha akıcı kaydırma ve daha düşük bellek kullanımı.',
    text_en: 'Smoother scrolling and lower memory use.',
  },
  {
    state: 'doing',
    title: 'Modern görünüm',
    title_en: 'Modern look',
    text_tr: 'Geri bildirimlerinize göre düzeltmeler.',
    text_en: 'Fixes based on your feedback.',
  },
  {
    state: 'planned',
    title: 'Rakiplerin prestiji, seviyesi ve ekipmanı',
    title_en: "Rivals' prestige, level and loadout",
    text_tr:
      "Hunt'ta rakip panelinde görünecek. Bilgiler outlasttrialsstats.com'dan geleceği için site sahibinin API izni vermesine bağlı. Sitede kayıtlı olmayan oyuncularda görünmez.",
    text_en:
      'Shown in the rival panel in Hunt. The data would come from outlasttrialsstats.com, so it depends on the site owner allowing us to use its API. Not shown for players the site does not track.',
  },
  {
    state: 'planned',
    title: 'Maç bilgileri',
    title_en: 'Match info',
    text_tr: 'Rakip panelinde ve maç özetinde iyileştirmeler.',
    text_en: 'Improvements to the rival panel and the match summary.',
  },
] as const;
