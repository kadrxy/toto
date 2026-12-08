// Code trials (puzzle format is not None), copied from TrialCatalog.cs and PuzzleCatalog.
export const TRIAL_NAMES: Record<string, string> = {
  "FPI_MT01": "Beguile the Children",
  "FPI_MT02": "Win the Truth",
  "CH_Trial": "Vindicate the Guilty",
  "CHJ_MT01": "Tilt The Scales of Justice",
  "CHJ_MT02": "Sentence the Prosecuted",
  "MH_Trial": "Poison the Medicine",
  "MHS_MT01": "Empty the Vault",
  "SR_Trial": "Liquidate the Union",
  "SRR_MT01": "Get Out the Vote",
  "SRR_MT02": "Disrupt the Neighborhood",
  "DTS_MT01": "Kidnap the Mistress",
  "RE_Trial": "Despoil the Auction",
  "RES_MT01": "Solve The Murder",
  "PF_Trial": "Locksock The Warden",
  "TS_Trial": "Silence the Idol",
  "TSR_MT01": "Cancel the Broadcast",
  "AET_MT02": "ESCAPE!",
};

const LOWER = new Map(Object.entries(TRIAL_NAMES).map(([k, v]) => [k.toLowerCase(), v]));

export function trialName(id: string): string {
  return LOWER.get(id.toLowerCase()) ?? id;
}
