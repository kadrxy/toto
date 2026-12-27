namespace TrialsOverlay.Core;

/// <summary>
/// The compiled English UI strings: the last step of every <see cref="StringTable"/> lookup, and its key set. Kept equal
/// to <c>locales/en-US.json</c>'s <c>app</c> by a test. A <see cref="WindowText"/> property's key is its own name; the
/// other classes use <c>Scene.</c>, <c>Design.</c>, <c>Region.</c> keys. A <c>{name}</c> placeholder is filled by <see cref="StringTable.Format"/>.
/// </summary>
public static class EnglishText
{
    public static IReadOnlyDictionary<string, string> All { get; } = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        // Window chrome and tabs
        { "TabLive", "Live status" },
        { "TabSettings", "Settings" },
        { "TabNotes", "What's new" },
        { "TabGeneral", "General" },
        { "Minimize", "Minimize" },
        { "Close", "Close" },
        { "StartFailed", "The Outlast Trials Overlay could not start: {reason}" },

        // Ayarlar
        { "SectionDesign", "Design" },
        { "SectionLanguage", "Language" },
        { "SectionCursor", "Cursor" },
        { "CursorGame", "Game cursor" },
        { "CursorSystem", "Windows cursor" },
        { "ScaleSetting", "Interface size" },
        { "ScaleAuto", "Automatic" },
        { "FontSetting", "Font" },
        { "ThemeSetting", "Theme" },
        { "ThemeModern", "Modern" },
        { "ThemeOutlast", "Outlast" },
        { "OutlastDesigns", "Live status design" },
        { "AmbientSetting", "Ambient light" },

        // Notlar
        { "NotesDisclaimer", "The Outlast Trials Overlay is an unofficial fan project; it is not affiliated with Red Barrels Inc. and is not endorsed or supported by them. \"The Outlast Trials\" and \"Outlast\" are trademarks of Red Barrels Inc.; the game art belongs to its owners." },
        { "NotesUpdates", "Updates" },
        { "NotesRoadmap", "Coming soon" },
        { "NotesMurkoff", "Murkoff notes" },
        { "RoadmapPlanned", "Planned" },
        { "RoadmapDoing", "In progress" },
        { "NotesEmpty", "Nothing here yet." },
        { "Maximize", "Maximize" },
        { "Restore", "Restore" },

        // The trial view
        { "LabelDifficulty", "Difficulty" },
        { "LabelRegion", "Region" },
        { "LabelTime", "Time" },
        { "LivePill", "Live" },
        { "Save", "Save" },
        { "Clear", "Clear" },
        { "SaveFailed", "Could not save: {reason}" },

        // What is saved
        { "TooManyToSave", "Your notes are over the 4 MiB limit" },
        { "DataLocked", "Your notes could not be read; changes are not being saved. Restart the app." },
        { "BrokenFile", "Your notes could not be read; the file was kept as {fileName}." },

        // Designs
        { "Design.5", "Plate" },
        { "Design.6", "Poster" },
        { "Design.7", "File" },
        { "DesignCardName", "Design: {name}" },
        { "FileHeader", "TRIAL FILE" },

        // The last trial under the scene text
        { "LastTrialLabel", "Last trial" },
        { "ShowLastTrial", "See last trial" },
        { "Back", "Back" },

        { "IslandSetting", "Floating island" },
        { "IslandDesignClassic", "Classic" },
        { "IslandDesignStrip", "Strip" },
        { "IslandDesignDossier", "Dossier" },
        { "IslandDesignCapsule", "Capsule" },
        { "IslandHint", "The game must run in borderless window mode" },
        { "SettingsLayout", "Layout" },
        { "LayoutIsland", "Island" },
        { "LayoutPanel", "Modifier panel" },
        { "LayoutReset", "Reset to default" },
        { "IslandSizeSetting", "Island size" },
        { "PanelSizeSetting", "Size" },
        { "PanelPerRowSetting", "Per row" },
        { "PanelFlowSetting", "Direction" },
        { "PanelFlowRows", "Side by side" },
        { "PanelFlowColumns", "Stacked" },
        // The match summary
        { "RivalTeam", "Rival team" },
        { "OwnTeam", "Your team" },
        { "RoleReagent", "Reagent" },
        { "RoleImposter", "Imposter" },
        { "RigStun", "Stun" },
        { "RigBlind", "Blind" },
        { "RigBarricade", "Barricade" },
        { "RigJammer", "Jammer" },
        { "RigHeal", "Heal" },
        { "RigXRay", "X-Ray" },
        { "RigStim", "Stim" },
        { "RigSteelTrap", "Steel Trap" },
        { "RigMotionSensor", "Motion Sensor" },
        { "RigDisguise", "Disguise" },
        { "RigLure", "Ex-Pop Lure" },
        { "LastMatch", "Last match" },
        { "IslandSheetGrade", "GRADE" },
        { "IslandSheetTime", "TIME" },
        { "IslandSheetScore", "SCORE" },
        { "IslandSheetDone", "COMPLETED" },
        { "IslandSheetFailed", "FAILED" },
        { "IslandSheetLast", "LAST TRIAL" },

        // Where the game is
        { "Scene.Closed", "The game is closed" },
        { "Scene.Starting", "The game is starting" },
        { "Scene.MainMenu", "You're in the main menu" },
        { "Scene.Lobby", "You're in the lobby" },
        { "Scene.TrialLoading", "The trial is loading" },
        { "OnlineGame", "playing on Steam" },
        { "OnlineApp", "using TOTO" },

        // Matchmaking regions
        { "Region.us-east-1", "US East" },
        { "Region.us-west-2", "US West" },
        { "Region.sa-east-1", "South America" },
        { "Region.eu-central-1", "Europe (Central)" },
        { "Region.ap-northeast-2", "Asia (Korea)" },
        { "Region.ap-southeast-1", "Asia (Singapore)" },
        { "Region.ap-southeast-2", "Oceania (Australia)" },

        // Online access
        { "AccessTitle", "Sign in" },
        { "AccessLine", "Sign in with your Discord account." },
        { "AccessConsent", "I agree that my Discord ID and my game profile ID are stored on the server." },
        { "AccessButton", "Sign in with Discord" },
        { "AccessWaiting", "Approve in your browser, then come back here." },
        { "AccessCancel", "Cancel" },
        { "AccessOffline", "Could not reach the server." },
        { "AccessRetry", "Try again" },
        { "AccessExpired", "The sign-in timed out." },
        { "AccessNoServer", "The app's other files are missing. Extract the whole zip to a folder and open TrialsOverlay.exe from that folder." },
        { "UpdateAvailable", "Version {version} is ready" },
        { "UpdateDownload", "Download" },
        { "UpdateDownloading", "Downloading update {version}…" },
        { "UpdateReady", "Update {version} is ready. It installs when you close the app." },
        { "UpdateRestart", "Restart now" },
        { "SettingsKeys", "Shortcuts" },
        { "KeyHide", "Hide / show" },
        { "KeyInfo", "Info row" },
        { "KeyPress", "Press a key…" },
        { "KeyNeedsTwo", "This key needs two of Ctrl, Shift and Alt" },
        { "KeyReserved", "This key can't be assigned" },
        { "KeyInUse", "This key is already set for {action}" },
        { "KeyTaken", "Another app is using this key" },
        { "BackgroundSetting", "Keep running in the background when closed" },
        { "StartupSetting", "Start with Windows" },
        { "TrayOpen", "Open" },
        { "TrayExit", "Exit" },
        { "TrayNotice", "Still running in the background" },
        { "ConsentNew", "The sign-in consent has changed: your Discord ID and your game profile ID are stored on the server." },
        { "ConsentAccept", "I accept" },
        { "ConsentLater", "Later" },
        { "AccountLine", "Account: {name}" },
        { "SignOut", "Sign out" },
        { "ProfileLabel", "Your outlasttrialsstats profile" },
        { "ProfileInvalid", "This is not an outlasttrialsstats profile link." },
        { "TabNotebook", "Notebook" },
        { "YourNote", "Your note" },
        { "NoteHint", "Write a note for this trial…" },
        { "NoteSaved", "Saved" },
        { "NoNote", "No note" },
        { "NoteTrialUnfit", "No note can be kept for this trial." },
    };
}
