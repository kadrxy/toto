namespace TrialsOverlay.Core;

/// <summary>
/// The compiled English UI strings: the last step of every <see cref="StringTable"/> lookup, and its key set. Kept equal
/// to <c>locales/en-US.json</c>'s <c>app</c> by a test. A <see cref="WindowText"/> property's key is its own name; the
/// other classes use <c>Scene.</c>, <c>Design.</c>, <c>Region.</c>, <c>Tray.</c> and <c>Overlay.</c>
/// keys. A <c>{name}</c> placeholder is filled by <see cref="StringTable.Format"/>.
/// </summary>
public static class EnglishText
{
    public static IReadOnlyDictionary<string, string> All { get; } = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        // Window chrome and tabs
        { "TabLive", "Live status" },
        { "TabSettings", "Settings" },
        { "TabCredits", "Credits" },
        { "TabGeneral", "General" },
        { "TabStats", "Stats" },
        { "StatsSavedCodes", "Saved codes" },
        { "StatsTrialsWithCodes", "Trials with codes" },
        { "StatsNoCodesYet", "No codes yet" },
        { "Minimize", "Minimize" },
        { "Close", "Close" },
        { "StartFailed", "Trials Overlay could not start: {reason}" },

        // Ayarlar
        { "SectionDesign", "Design" },
        { "SectionData", "Data" },
        { "SectionLanguage", "Language" },
        { "SectionCursor", "Cursor" },
        { "CursorGame", "Game cursor" },
        { "CursorSystem", "Windows cursor" },

        // Emeği geçenler
        { "CreditsDeveloper", "Developer" },
        { "CreditsThanks", "Special thanks" },
        { "ThanksAssets", "Game art and cursor" },
        { "CreditsTranslators", "Translators" },
        { "CreditsFonts", "Fonts" },
        { "CreditsFooter", "Trials Overlay is an unofficial fan project; it is not affiliated with Red Barrels Inc. and is not endorsed or supported by them. \"The Outlast Trials\" and \"Outlast\" are trademarks of Red Barrels Inc.; the game art belongs to its owners." },
        { "CreditsContributors", "Contributors" },
        { "CreditsContributorsSummary", "People: {people} · Codes: {codes}" },
        { "CreditsCodeCount", "Codes: {count}" },
        { "CreditsMurkoff", "Murkoff" },
        { "Maximize", "Maximize" },
        { "Restore", "Restore" },

        // The trial view and its code section
        { "LabelDifficulty", "Difficulty" },
        { "LabelSeed", "Seed" },
        { "LabelRegion", "Region" },
        { "LabelTime", "Time" },
        { "CodeHeader", "CODE" },
        { "Stamp", "SAVED" },
        { "Save", "Save" },
        { "Clear", "Clear" },
        { "Edit", "Edit" },
        { "FreeTextHint", "Type the code" },
        { "SaveFailed", "Could not save: {reason}" },
        { "DateFormat", "MMM d, yyyy HH:mm" },
        { "OwnEntry", "Your entry · {date}" },
        { "OwnEntryWithDifficulty", "Your entry · {difficulty} · {date}" },
        { "SourceAdded", "Added by {name}" },
        { "SourceArchive", "Community archive" },
        { "VoteUp", "Correct" },
        { "VoteDown", "Wrong" },

        // Veriler
        { "ColTrial", "Trial" },
        { "ColSeed", "Seed" },
        { "ColCode", "Code" },
        { "ColDate", "Date" },
        { "Export", "Export" },
        { "Import", "Import" },
        { "ImportNote", "If you already have an entry for the same trial and seed, yours is kept." },
        { "DeleteAll", "Delete all" },
        { "DeleteAllNote", "Deletes every saved code on this computer and the ones you shared with the community. This cannot be undone." },
        { "DeleteOne", "Delete" },
        { "Empty", "No entries yet" },
        { "ConfirmDelete", "Delete the entry for {trialName} ({seedLabel})? If you shared it with the community, it is removed there too." },
        { "ConfirmDeleteAll", "Delete all your entries? The ones you shared with the community are removed too. This cannot be undone." },
        { "Exported", "Codes exported: {count}." },
        { "ExportFailed", "Could not export: {reason}" },
        { "Imported", "{added} added, {same} already there." },
        { "ImportedDiffering", "{differing} had a different code; yours was kept." },
        { "ImportedInvalid", "{invalid} skipped as invalid." },
        { "ImportFailed", "Could not import: the file is not a valid Trials Overlay file." },
        { "ImportReadFailed", "Could not import: {reason}" },
        { "ExportFileName", "trials-overlay-codes.json" },
        { "FileFilter", "Trials Overlay codes (*.json)|*.json" },
        { "TooManyToSave", "The save file is over the 4 MiB limit" },
        { "DataLocked", "The save file could not be read; changes are not being saved. Restart the app." },
        { "BrokenFile", "The save file could not be read; it was kept as {fileName}." },

        // Designs
        { "Design.5", "Plate" },
        { "Design.6", "Poster" },
        { "Design.7", "File" },
        { "DesignCardName", "Design: {name}" },
        { "PosterKnown", "Seed {seedLabel} is in your table" },
        { "PosterEntry", "No entry yet for seed {seedLabel}" },
        { "PosterNotes", "Your notes for this trial" },
        { "FileHeader", "TRIAL FILE" },
        { "FileSeedNo", "SEED No. {label}" },

        // The last trial under the scene text
        { "LastTrialLabel", "Last trial" },
        { "LastTrialSummary", "{title} · Seed {seedLabel}" },
        { "LastTrialCode", "Code: {code}" },
        { "LastTrialNoCode", "No code saved" },
        { "LastTrialNothingToShare", "Nothing to share" },
        { "ShowLastTrial", "See last trial" },
        { "Back", "Back" },

        // No-code trials, mirror mode, Win the Truth and Beguile the Children
        { "NoCodeTitle", "Nothing to share in this trial" },
        { "NoCodeLine", "Map info is coming soon." },
        { "MirrorBadge", "Mirror mode" },
        { "MirrorToFlat", "Mirror mode. Press to see it unmirrored." },
        { "MirrorToMirrored", "Mirror mode. Press to see it mirrored." },
        { "TruthRound", "Round {n}" },
        { "TruthGroundFloor", "Ground floor" },
        { "TruthUpperFloors", "Upper floors" },
        { "SymbolCrown", "Crown" },
        { "SymbolHeart", "Heart" },
        { "SymbolClub", "Club" },
        { "SymbolSpades", "Spade" },
        { "SymbolDiamond", "Diamond" },
        { "SymbolStar", "Star" },
        { "SymbolEye", "Eye" },
        { "SymbolMoon", "Moon" },
        { "SymbolFire", "Fire" },
        { "SymbolBunny", "Bunny" },
        { "SignSleep", "Sleep" },
        { "SignApple", "Apple" },
        { "SignBook", "Book" },
        { "SignCleaning", "Cleaning" },
        { "SignDumbbells", "Dumbbells" },
        { "SignWater", "Water" },
        { "SignSharing", "Sharing" },
        { "SignWashhands", "Hand washing" },
        { "SignBrushteeth", "Toothbrushing" },

        // Where the game is
        { "Scene.Closed", "The game is closed" },
        { "Scene.Starting", "The game is starting" },
        { "Scene.MainMenu", "You're in the main menu" },
        { "Scene.Lobby", "You're in the lobby" },
        { "Scene.TrialLoading", "The trial is loading" },

        // Matchmaking regions
        { "Region.us-east-1", "US East" },
        { "Region.us-west-2", "US West" },
        { "Region.sa-east-1", "South America" },
        { "Region.eu-central-1", "Europe (Central)" },
        { "Region.ap-northeast-2", "Asia (Korea)" },
        { "Region.ap-southeast-1", "Asia (Singapore)" },
        { "Region.ap-southeast-2", "Oceania (Australia)" },

        // Tray menu
        { "Tray.ToggleLabel", "Show / Hide" },
        { "Tray.Exit", "Exit" },
        { "Tray.TooltipNoHotkey", "Trials Overlay (hotkey unavailable)" },

        // The overlay (--overlay)
        { "Overlay.Seed", "Seed: {seed}" },
        { "Overlay.Time", "Time: {time}" },
        { "Overlay.Region", "Region: {region}" },

        // Online access
        { "AccessTitle", "Sign in" },
        { "AccessLine", "Sign in with your Discord account." },
        { "AccessConsent", "I agree that my Discord ID, my game profile ID and the codes I save are stored on the server, and that the codes I share are shown with my in-game name and avatar." },
        { "AccessButton", "Sign in with Discord" },
        { "AccessWaiting", "Approve in your browser, then come back here." },
        { "AccessCancel", "Cancel" },
        { "AccessNoRole", "This Discord account is not allowed yet. Message the app's owner for access." },
        { "AccessOtherAccount", "Sign in with another account" },
        { "AccessOffline", "Could not reach the server." },
        { "AccessRetry", "Try again" },
        { "AccessExpired", "The sign-in timed out." },
        { "AccessNoServer", "The server setting is missing." },
        { "UpdateAvailable", "Version {version} is ready" },
        { "UpdateDownload", "Download" },
        { "UpdateDownloading", "Downloading update {version}…" },
        { "UpdateReady", "Update {version} is ready. It installs when you close the app." },
        { "UpdateRestart", "Restart now" },
        { "ConsentNew", "The sign-in consent has changed: your game profile id is stored and the codes you share show your in-game name and avatar." },
        { "ConsentAccept", "I accept" },
        { "ConsentLater", "Later" },
        { "CommunityCount", "Community codes: {count}" },
        { "AccountLine", "Account: {name}" },
        { "SignOut", "Sign out" },
    };
}
