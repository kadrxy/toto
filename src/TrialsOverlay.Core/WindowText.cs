namespace TrialsOverlay.Core;

/// <summary>
/// The window app's strings in the active language (<see cref="Strings.Current"/>, read at each use). A property's key
/// is its own name; a method fills placeholders named after its parameters. The constants are never translated.
/// </summary>
public static class WindowText
{
    public const string WindowTitle = "The Outlast Trials Overlay";

    public static string TabLive => Strings.Current.Get(nameof(TabLive));
    public static string TabSettings => Strings.Current.Get(nameof(TabSettings));
    public static string TabNotes => Strings.Current.Get(nameof(TabNotes));
    public static string TabGeneral => Strings.Current.Get(nameof(TabGeneral));
    public static string TabNotebook => Strings.Current.Get(nameof(TabNotebook));

    public static string Minimize => Strings.Current.Get(nameof(Minimize));
    public static string Close => Strings.Current.Get(nameof(Close));
    public static string Maximize => Strings.Current.Get(nameof(Maximize));
    public static string Restore => Strings.Current.Get(nameof(Restore));

    public static string StartFailed(string reason) => Strings.Current.Format(nameof(StartFailed), (nameof(reason), reason));

    // --- İlerleme ---
    public static string TabProgress => Strings.Current.Get(nameof(TabProgress));
    public static string ProgressCalculator => Strings.Current.Get(nameof(ProgressCalculator));
    public static string ProgressTactics => Strings.Current.Get(nameof(ProgressTactics));
    public static string ProgressAuto => Strings.Current.Get(nameof(ProgressAuto));
    public static string ProgressCheck => Strings.Current.Get(nameof(ProgressCheck));
    public static string ProgressCheckHint => Strings.Current.Get(nameof(ProgressCheckHint));
    public static string ProgressYourLevel => Strings.Current.Get(nameof(ProgressYourLevel));
    public static string ProgressLevel => Strings.Current.Get(nameof(ProgressLevel));
    public static string ProgressPrestige => Strings.Current.Get(nameof(ProgressPrestige));
    public static string ProgressTokens => Strings.Current.Get(nameof(ProgressTokens));
    public static string ProgressEventTokens => Strings.Current.Get(nameof(ProgressEventTokens));
    public static string ProgressAddXp => Strings.Current.Get(nameof(ProgressAddXp));
    public static string ProgressGoal => Strings.Current.Get(nameof(ProgressGoal));
    public static string ProgressLess => Strings.Current.Get(nameof(ProgressLess));
    public static string ProgressMore => Strings.Current.Get(nameof(ProgressMore));
    public static string ProgressRuns(int count) => Strings.Current.Format(nameof(ProgressRuns), (nameof(count), count));
    public static string ProgressNoRuns => Strings.Current.Get(nameof(ProgressNoRuns));
    public static string ProgressPerTrial => Strings.Current.Get(nameof(ProgressPerTrial));
    public static string ProgressAverage => Strings.Current.Get(nameof(ProgressAverage));
    public static string ProgressManual => Strings.Current.Get(nameof(ProgressManual));
    public static string ProgressXp => Strings.Current.Get(nameof(ProgressXp));
    public static string XpCompletion => Strings.Current.Get(nameof(XpCompletion));
    public static string XpGrade => Strings.Current.Get(nameof(XpGrade));
    public static string XpPerformance => Strings.Current.Get(nameof(XpPerformance));
    public static string XpBonus => Strings.Current.Get(nameof(XpBonus));
    public static string PlanTrialsOnly => Strings.Current.Get(nameof(PlanTrialsOnly));
    public static string PlanWithRebirth => Strings.Current.Get(nameof(PlanWithRebirth));
    public static string PlanFastest => Strings.Current.Get(nameof(PlanFastest));
    public static string PlanTrialUnit => Strings.Current.Get(nameof(PlanTrialUnit));
    public static string PlanTrialOne => Strings.Current.Get(nameof(PlanTrialOne));
    public static string PlanTrialFew => Strings.Current.Get(nameof(PlanTrialFew));

    /// <summary>The word after a number of trials, in the form the language gives that number.</summary>
    public static string TrialWord(int count) => PluralForms.Of(Strings.Current.Culture.TwoLetterISOLanguageName, count) switch
    {
        PluralForm.One => PlanTrialOne,
        PluralForm.Few => PlanTrialFew,
        _ => PlanTrialUnit,
    };

    public static string PlanRebirthUnit => Strings.Current.Get(nameof(PlanRebirthUnit));
    public static string PlanReady(int count) => Strings.Current.Format(nameof(PlanReady), (nameof(count), count));
    public static string PlanPerLevel => Strings.Current.Get(nameof(PlanPerLevel));
    public static string PlanUseEvents => Strings.Current.Get(nameof(PlanUseEvents));
    public static string PlanReached => Strings.Current.Get(nameof(PlanReached));
    public static string SpanMinutes(int minutes) => Strings.Current.Format(nameof(SpanMinutes), (nameof(minutes), minutes));
    public static string SpanHours(int hours, int minutes) => Strings.Current.Format(nameof(SpanHours), (nameof(hours), hours), (nameof(minutes), minutes));
    public static string TacticsAction => Strings.Current.Get(nameof(TacticsAction));
    public static string TacticsScore => Strings.Current.Get(nameof(TacticsScore));
    public static string ActSecondary => Strings.Current.Get(nameof(ActSecondary));
    public static string ActCompletion => Strings.Current.Get(nameof(ActCompletion));
    public static string ActHelpUp => Strings.Current.Get(nameof(ActHelpUp));
    public static string ActDocument => Strings.Current.Get(nameof(ActDocument));
    public static string ActBlind => Strings.Current.Get(nameof(ActBlind));
    public static string ActStun => Strings.Current.Get(nameof(ActStun));
    public static string ActHeadshot => Strings.Current.Get(nameof(ActHeadshot));
    public static string ActDistract => Strings.Current.Get(nameof(ActDistract));
    public static string ActThrow => Strings.Current.Get(nameof(ActThrow));
    public static string ActItems => Strings.Current.Get(nameof(ActItems));
    public static string ActHide => Strings.Current.Get(nameof(ActHide));
    public static string ActLockpick => Strings.Current.Get(nameof(ActLockpick));
    public static string ActDamage => Strings.Current.Get(nameof(ActDamage));
    public static string TacticsAPlus => Strings.Current.Get(nameof(TacticsAPlus));
    public static string TacticsScoreUnit => Strings.Current.Get(nameof(TacticsScoreUnit));
    public static string TacticsDamage => Strings.Current.Get(nameof(TacticsDamage));
    public static string TacticsForYou(int from, int to) => Strings.Current.Format(nameof(TacticsForYou), (nameof(from), from), (nameof(to), to));
    public static string TacticsTrials(int count) => Strings.Current.Format(nameof(TacticsTrials), (nameof(count), count));
    public static string TacticsHeadBrick => Strings.Current.Get(nameof(TacticsHeadBrick));
    public static string TacticsHeadBrickNote => Strings.Current.Get(nameof(TacticsHeadBrickNote));
    public static string TacticsSame => Strings.Current.Get(nameof(TacticsSame));
    public static string TacticsTimes(int count) => Strings.Current.Format(nameof(TacticsTimes), (nameof(count), count));
    public static string TacticsAtMost => Strings.Current.Get(nameof(TacticsAtMost));
    public static string TacticsNeedLevel => Strings.Current.Get(nameof(TacticsNeedLevel));
    public static string IslandXp(string xp) => Strings.Current.Format(nameof(IslandXp), (nameof(xp), xp));

    // --- Ayarlar ---
    public static string SectionDesign => Strings.Current.Get(nameof(SectionDesign));
    public static string SectionLanguage => Strings.Current.Get(nameof(SectionLanguage));
    public static string SectionCursor => Strings.Current.Get(nameof(SectionCursor));
    public static string CursorGame => Strings.Current.Get(nameof(CursorGame));
    public static string CursorSystem => Strings.Current.Get(nameof(CursorSystem));
    public static string ScaleSetting => Strings.Current.Get(nameof(ScaleSetting));
    public static string ScaleAuto => Strings.Current.Get(nameof(ScaleAuto));
    public static string FontSetting => Strings.Current.Get(nameof(FontSetting));
    public static string ThemeSetting => Strings.Current.Get(nameof(ThemeSetting));
    public static string ThemeModern => Strings.Current.Get(nameof(ThemeModern));
    public static string ThemeOutlast => Strings.Current.Get(nameof(ThemeOutlast));
    public static string OutlastDesigns => Strings.Current.Get(nameof(OutlastDesigns));
    public static string AmbientSetting => Strings.Current.Get(nameof(AmbientSetting));

    /// <summary>A theme's name on its Tasarım card.</summary>
    public static string ThemeName(AppTheme theme) => theme == AppTheme.Outlast ? ThemeOutlast : ThemeModern;

    // --- Notes ---
    public static string NotesDisclaimer => Strings.Current.Get(nameof(NotesDisclaimer));
    public static string NotesUpdates => Strings.Current.Get(nameof(NotesUpdates));
    public static string NotesRoadmap => Strings.Current.Get(nameof(NotesRoadmap));
    public static string NotesMurkoff => Strings.Current.Get(nameof(NotesMurkoff));
    public static string RoadmapPlanned => Strings.Current.Get(nameof(RoadmapPlanned));
    public static string RoadmapDoing => Strings.Current.Get(nameof(RoadmapDoing));
    public static string NotesEmpty => Strings.Current.Get(nameof(NotesEmpty));

    // The trial's place in an Escalation run, before the map's name.
    public static string EscalationStage(int stage) => Strings.Current.Format(nameof(EscalationStage), (nameof(stage), stage));
    public static string LabelDifficulty => Strings.Current.Get(nameof(LabelDifficulty));
    public static string LabelRegion => Strings.Current.Get(nameof(LabelRegion));
    public static string LabelTime => Strings.Current.Get(nameof(LabelTime));
    /// <summary>The Modern hero's pill on the run being played now (Canlı).</summary>
    public static string LivePill => Strings.Current.Get(nameof(LivePill));

    public const string Unknown = "—";

    public static string TooManyToSave => Strings.Current.Get(nameof(TooManyToSave));
    public static string DataLocked => Strings.Current.Get(nameof(DataLocked));

    public static string Scene(GameScene scene) =>
        Enum.IsDefined(scene) ? Strings.Current.Get("Scene." + scene) : throw new ArgumentOutOfRangeException(nameof(scene));

    // --- Trial view ---
    public static string Save => Strings.Current.Get(nameof(Save));
    public static string Clear => Strings.Current.Get(nameof(Clear));
    public static string Edit => Strings.Current.Get(nameof(Edit));

    public static string SaveFailed(string reason) => Strings.Current.Format(nameof(SaveFailed), (nameof(reason), reason));

    public static string BrokenFile(string fileName) => Strings.Current.Format(nameof(BrokenFile), (nameof(fileName), fileName));

    // --- Designs (stage 3) ---
    public static string FileHeader => Strings.Current.Get(nameof(FileHeader));

    /// <summary>The picker name of a design; an undefined value gives the default design's name.</summary>
    public static string DesignName(DesignId design) => Strings.Current.Get(design switch
    {
        DesignId.Design6 => "Design.6",
        DesignId.Design7 => "Design.7",
        _ => "Design.5",
    });

    public static string DesignCardName(string name) => Strings.Current.Format(nameof(DesignCardName), (nameof(name), name));

    // --- Last trial under the scene text (stage 3) ---
    public static string LastTrialLabel => Strings.Current.Get(nameof(LastTrialLabel));
    public static string ShowLastTrial => Strings.Current.Get(nameof(ShowLastTrial));
    public static string Back => Strings.Current.Get(nameof(Back));

    public static string IslandSetting => Strings.Current.Get(nameof(IslandSetting));
    public static string IslandDesignClassic => Strings.Current.Get(nameof(IslandDesignClassic));
    public static string IslandDesignStrip => Strings.Current.Get(nameof(IslandDesignStrip));
    public static string IslandDesignDossier => Strings.Current.Get(nameof(IslandDesignDossier));
    public static string IslandDesignCapsule => Strings.Current.Get(nameof(IslandDesignCapsule));

    /// <summary>The name of one floating-island design (the picker's card).</summary>
    public static string IslandDesignName(IslandDesign design) => design switch
    {
        IslandDesign.Strip => IslandDesignStrip,
        IslandDesign.Dossier => IslandDesignDossier,
        IslandDesign.Capsule => IslandDesignCapsule,
        _ => IslandDesignClassic,
    };

    public static string LevelDesignPlate => Strings.Current.Get(nameof(LevelDesignPlate));
    public static string LevelDesignRing => Strings.Current.Get(nameof(LevelDesignRing));
    public static string LevelDesignBar => Strings.Current.Get(nameof(LevelDesignBar));
    public static string LevelDesignPaper => Strings.Current.Get(nameof(LevelDesignPaper));

    /// <summary>The name of one level panel design (the picker's card); the capsule is the island's word.</summary>
    public static string LevelDesignName(LevelDesign design) => design switch
    {
        LevelDesign.Capsule => IslandDesignCapsule,
        LevelDesign.Ring => LevelDesignRing,
        LevelDesign.Bar => LevelDesignBar,
        LevelDesign.Paper => LevelDesignPaper,
        _ => LevelDesignPlate,
    };

    /// <summary>The level panel's goal counter (Ayarlar > Düzen).</summary>
    public static string LevelCounter => Strings.Current.Get(nameof(LevelCounter));

    /// <summary>The stamp of the level panel's paper design when a trial raised the level.</summary>
    public static string LevelRaised => Strings.Current.Get(nameof(LevelRaised));

    public static string IslandHint => Strings.Current.Get(nameof(IslandHint));

    // The Düzen tab (Ayarlar): its pieces (the goal counter is LevelCounter) and the reset button.
    public static string SettingsLayout => Strings.Current.Get(nameof(SettingsLayout));
    public static string LayoutIsland => Strings.Current.Get(nameof(LayoutIsland));
    public static string LayoutPanel => Strings.Current.Get(nameof(LayoutPanel));
    public static string LayoutLevel => Strings.Current.Get(nameof(LayoutLevel));
    public static string LayoutReset => Strings.Current.Get(nameof(LayoutReset));
    public static string LayoutResetAll => Strings.Current.Get(nameof(LayoutResetAll));

    // Düzen: when a piece shows, how it looks, what it says and where a part of it hangs.
    public static string HudVisible => Strings.Current.Get(nameof(HudVisible));
    public static string HudAlways => Strings.Current.Get(nameof(HudAlways));
    public static string HudTrial => Strings.Current.Get(nameof(HudTrial));
    public static string HudLobby => Strings.Current.Get(nameof(HudLobby));
    public static string HudChange => Strings.Current.Get(nameof(HudChange));
    public static string HudOff => Strings.Current.Get(nameof(HudOff));
    public static string HudSeconds => Strings.Current.Get(nameof(HudSeconds));
    public static string HudLook => Strings.Current.Get(nameof(HudLook));
    public static string HudOpacity => Strings.Current.Get(nameof(HudOpacity));
    public static string HudParts => Strings.Current.Get(nameof(HudParts));
    public static string HudTime => Strings.Current.Get(nameof(HudTime));
    public static string HudMap => Strings.Current.Get(nameof(HudMap));
    public static string HudDifficulty => Strings.Current.Get(nameof(HudDifficulty));
    public static string HudResult => Strings.Current.Get(nameof(HudResult));
    public static string HudNames => Strings.Current.Get(nameof(HudNames));
    public static string HudNext => Strings.Current.Get(nameof(HudNext));
    public static string HudPosition => Strings.Current.Get(nameof(HudPosition));
    public static string HudMapSide => Strings.Current.Get(nameof(HudMapSide));
    public static string HudBelow => Strings.Current.Get(nameof(HudBelow));
    public static string HudAbove => Strings.Current.Get(nameof(HudAbove));
    public static string HudLeft => Strings.Current.Get(nameof(HudLeft));
    public static string HudRight => Strings.Current.Get(nameof(HudRight));
    public static string HudFree => Strings.Current.Get(nameof(HudFree));

    public static string HudShowName(HudShow show) => show switch
    {
        HudShow.Trial => HudTrial,
        HudShow.Lobby => HudLobby,
        HudShow.Change => HudChange,
        HudShow.Off => HudOff,
        _ => HudAlways,
    };

    public static string HudSideName(HudSide side) => side switch
    {
        HudSide.Above => HudAbove,
        HudSide.Left => HudLeft,
        HudSide.Right => HudRight,
        HudSide.Free => HudFree,
        _ => HudBelow,
    };
    // The match summary.
    public static string RivalTeam => Strings.Current.Get(nameof(RivalTeam));
    public static string OwnTeam => Strings.Current.Get(nameof(OwnTeam));
    public static string RoleReagent => Strings.Current.Get(nameof(RoleReagent));
    public static string RoleImposter => Strings.Current.Get(nameof(RoleImposter));
    public static string RigStun => Strings.Current.Get(nameof(RigStun));
    public static string RigBlind => Strings.Current.Get(nameof(RigBlind));
    public static string RigBarricade => Strings.Current.Get(nameof(RigBarricade));
    public static string RigJammer => Strings.Current.Get(nameof(RigJammer));
    public static string RigHeal => Strings.Current.Get(nameof(RigHeal));
    public static string RigXRay => Strings.Current.Get(nameof(RigXRay));
    public static string RigStim => Strings.Current.Get(nameof(RigStim));
    public static string RigSteelTrap => Strings.Current.Get(nameof(RigSteelTrap));
    public static string RigMotionSensor => Strings.Current.Get(nameof(RigMotionSensor));
    public static string RigDisguise => Strings.Current.Get(nameof(RigDisguise));
    public static string RigLure => Strings.Current.Get(nameof(RigLure));
    public static string LastMatch => Strings.Current.Get(nameof(LastMatch));

    /// <summary>The name of a rig or an Imposter tool on the match summary.</summary>
    public static string Rig(RigId rig) => rig switch
    {
        RigId.Stun => RigStun,
        RigId.Blind => RigBlind,
        RigId.Barricade => RigBarricade,
        RigId.Jammer => RigJammer,
        RigId.Heal => RigHeal,
        RigId.XRay => RigXRay,
        RigId.Stim => RigStim,
        RigId.SteelTrap => RigSteelTrap,
        RigId.MotionSensor => RigMotionSensor,
        RigId.Disguise => RigDisguise,
        RigId.Lure => RigLure,
        _ => throw new ArgumentOutOfRangeException(nameof(rig)),
    };

    /// <summary>A Hunt role's name.</summary>
    public static string Role(HuntRole role) => role == HuntRole.Imposter ? RoleImposter : RoleReagent;

    public static string PanelSizeSetting => Strings.Current.Get(nameof(PanelSizeSetting));
    public static string PanelPerRowSetting => Strings.Current.Get(nameof(PanelPerRowSetting));
    public static string PanelFlowSetting => Strings.Current.Get(nameof(PanelFlowSetting));
    public static string PanelFlowRows => Strings.Current.Get(nameof(PanelFlowRows));
    public static string PanelFlowColumns => Strings.Current.Get(nameof(PanelFlowColumns));
    public static string IslandSheetGrade => Strings.Current.Get(nameof(IslandSheetGrade));
    public static string IslandSheetTime => Strings.Current.Get(nameof(IslandSheetTime));
    public static string IslandSheetScore => Strings.Current.Get(nameof(IslandSheetScore));
    public static string IslandSheetXp => Strings.Current.Get(nameof(IslandSheetXp));
    public static string IslandSheetDone => Strings.Current.Get(nameof(IslandSheetDone));
    public static string IslandSheetFailed => Strings.Current.Get(nameof(IslandSheetFailed));
    public static string IslandSheetLast => Strings.Current.Get(nameof(IslandSheetLast));
    // --- The scene card's online line: each stands after its count ---
    public static string OnlineGame => Strings.Current.Get(nameof(OnlineGame));
    public static string OnlineApp => Strings.Current.Get(nameof(OnlineApp));

    /// <summary>What a supporter of the app gets, the same in every language: the badge beside the name.</summary>
    public const string Plus = "TOTO+";

    // --- The player's own notes ---
    public static string YourNote => Strings.Current.Get(nameof(YourNote));
    /// <summary>What an empty note field says.</summary>
    public static string NoteHint => Strings.Current.Get(nameof(NoteHint));
    public static string NoteSaved => Strings.Current.Get(nameof(NoteSaved));
    public static string NoNote => Strings.Current.Get(nameof(NoNote));
    /// <summary>Why a note was not saved whose trial has an id no note can be kept under.</summary>
    public static string NoteTrialUnfit => Strings.Current.Get(nameof(NoteTrialUnfit));
    
    /// <summary>How many of a note's characters are used: "3,812 / 4,000", in the language's digits grouping.</summary>
    public static string NoteCount(int length) => string.Format(Strings.Current.Culture, "{0:N0} / {1:N0}", length, NoteBook.MaxLength);
    
    // --- Online access ---
    public static string AccessTitle => Strings.Current.Get(nameof(AccessTitle));
    public static string AccessLine => Strings.Current.Get(nameof(AccessLine));
    public static string AccessConsent => Strings.Current.Get(nameof(AccessConsent));
    public static string AccessButton => Strings.Current.Get(nameof(AccessButton));
    public static string AccessWaiting => Strings.Current.Get(nameof(AccessWaiting));
    public static string AccessCancel => Strings.Current.Get(nameof(AccessCancel));
    public static string AccessOffline => Strings.Current.Get(nameof(AccessOffline));
    public static string AccessRetry => Strings.Current.Get(nameof(AccessRetry));
    public static string AccessExpired => Strings.Current.Get(nameof(AccessExpired));
    public static string AccessNoServer => Strings.Current.Get(nameof(AccessNoServer));
    public static string AccessNotJoined => Strings.Current.Get(nameof(AccessNotJoined));
    public static string AccessJoin => Strings.Current.Get(nameof(AccessJoin));
    /// <summary>The bar while there is time left to join the Discord server; <paramref name="date"/>: the last day.</summary>
    public static string JoinBefore(string date) => Strings.Current.Format(nameof(JoinBefore), (nameof(date), date));
    public static string UpdateAvailable(string version) => Strings.Current.Format(nameof(UpdateAvailable), (nameof(version), version));
    public static string UpdateDownload => Strings.Current.Get(nameof(UpdateDownload));
    public static string UpdateDownloading(string version) => Strings.Current.Format(nameof(UpdateDownloading), (nameof(version), version));
    public static string UpdateReady(string version) => Strings.Current.Format(nameof(UpdateReady), (nameof(version), version));
    public static string UpdateRestart => Strings.Current.Get(nameof(UpdateRestart));
    // Ayarlar > Kısayollar: the tab, the actions' names, the keycap while it captures and the four refusals. A chord's text is data.
    public static string SettingsKeys => Strings.Current.Get(nameof(SettingsKeys));
    public static string KeyHide => Strings.Current.Get(nameof(KeyHide));
    public static string KeyInfo => Strings.Current.Get(nameof(KeyInfo));
    public static string KeyPress => Strings.Current.Get(nameof(KeyPress));
    public static string KeyNeedsTwo => Strings.Current.Get(nameof(KeyNeedsTwo));
    public static string KeyReserved => Strings.Current.Get(nameof(KeyReserved));
    public static string KeyInUse(string action) => Strings.Current.Format(nameof(KeyInUse), (nameof(action), action));
    public static string KeyTaken => Strings.Current.Get(nameof(KeyTaken));
    // Background mode: the Genel switch, the tray menu's Aç and Çık (its third item is UpdateRestart) and the balloon after the first close; and
    // the start with Windows switch under it.
    public static string BackgroundSetting => Strings.Current.Get(nameof(BackgroundSetting));
    public static string StartupSetting => Strings.Current.Get(nameof(StartupSetting));
    public static string TrayOpen => Strings.Current.Get(nameof(TrayOpen));
    public static string TrayExit => Strings.Current.Get(nameof(TrayExit));
    public static string TrayNotice => Strings.Current.Get(nameof(TrayNotice));
    public static string ConsentNew => Strings.Current.Get(nameof(ConsentNew));
    public static string ConsentAccept => Strings.Current.Get(nameof(ConsentAccept));
    public static string ConsentLater => Strings.Current.Get(nameof(ConsentLater));
    public static string AnnouncementClose => Strings.Current.Get(nameof(AnnouncementClose));
    public static string AccountLine(string name) => Strings.Current.Format(nameof(AccountLine), (nameof(name), name));
    public static string SignOut => Strings.Current.Get(nameof(SignOut));
    public static string ProfileLabel => Strings.Current.Get(nameof(ProfileLabel));
    public static string ProfileInvalid => Strings.Current.Get(nameof(ProfileInvalid));
}
