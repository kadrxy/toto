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
    public static string TabStats => Strings.Current.Get(nameof(TabStats));
    public static string StatsSavedCodes => Strings.Current.Get(nameof(StatsSavedCodes));
    public static string StatsTrialsWithCodes => Strings.Current.Get(nameof(StatsTrialsWithCodes));
    public static string StatsNoCodesYet => Strings.Current.Get(nameof(StatsNoCodesYet));

    public static string Minimize => Strings.Current.Get(nameof(Minimize));
    public static string Close => Strings.Current.Get(nameof(Close));
    public static string Maximize => Strings.Current.Get(nameof(Maximize));
    public static string Restore => Strings.Current.Get(nameof(Restore));

    public static string StartFailed(string reason) => Strings.Current.Format(nameof(StartFailed), (nameof(reason), reason));

    // --- Ayarlar ---
    public static string SectionDesign => Strings.Current.Get(nameof(SectionDesign));
    public static string SectionData => Strings.Current.Get(nameof(SectionData));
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

    // --- Notes and contributors ---
    public static string NotesDisclaimer => Strings.Current.Get(nameof(NotesDisclaimer));
    public static string NotesUpdates => Strings.Current.Get(nameof(NotesUpdates));
    public static string NotesRoadmap => Strings.Current.Get(nameof(NotesRoadmap));
    public static string NotesMurkoff => Strings.Current.Get(nameof(NotesMurkoff));
    public static string RoadmapPlanned => Strings.Current.Get(nameof(RoadmapPlanned));
    public static string RoadmapDoing => Strings.Current.Get(nameof(RoadmapDoing));
    public static string NotesEmpty => Strings.Current.Get(nameof(NotesEmpty));
    public static string CreditsContributors => Strings.Current.Get(nameof(CreditsContributors));
    public static string CreditsCodeCount(int count) => Strings.Current.Format(nameof(CreditsCodeCount), (nameof(count), count));

    public static string LabelDifficulty => Strings.Current.Get(nameof(LabelDifficulty));
    public static string LabelSeed => Strings.Current.Get(nameof(LabelSeed));
    public static string LabelRegion => Strings.Current.Get(nameof(LabelRegion));
    public static string LabelTime => Strings.Current.Get(nameof(LabelTime));
    /// <summary>The Modern hero's pill on the run being played now (Canlı).</summary>
    public static string LivePill => Strings.Current.Get(nameof(LivePill));

    public const string Unknown = "—";
    public static string CodeHeader => Strings.Current.Get(nameof(CodeHeader));
    public static string Stamp => Strings.Current.Get(nameof(Stamp));

    public static string TooManyToSave => Strings.Current.Get(nameof(TooManyToSave));
    public static string DataLocked => Strings.Current.Get(nameof(DataLocked));

    public static string Scene(GameScene scene) =>
        Enum.IsDefined(scene) ? Strings.Current.Get("Scene." + scene) : throw new ArgumentOutOfRangeException(nameof(scene));

    // --- Murder machines (Task 9a) ---
    public const string MurderKiller = "KILLER";
    public const string MurderWeapon = "WEAPON";
    public const string MurderRoom = "ROOM";
    public const string MurderUnknown = "?";

    // --- Trial view and code section (Task 8) ---
    public static string Save => Strings.Current.Get(nameof(Save));
    public static string Clear => Strings.Current.Get(nameof(Clear));
    public static string Edit => Strings.Current.Get(nameof(Edit));

    public static string SaveFailed(string reason) => Strings.Current.Format(nameof(SaveFailed), (nameof(reason), reason));

    /// <summary>The date and time with the language's <c>DateFormat</c> and culture; a broken format gives compiled English's.</summary>
    public static string EntryDate(DateTimeOffset savedAt)
    {
        var table = Strings.Current;
        try { return savedAt.ToString(table.Get("DateFormat"), table.Culture); }
        catch (FormatException) { return savedAt.ToString(EnglishText.All["DateFormat"], table.Culture); }
    }

    public static string OwnEntry(string? logDifficulty, DateTimeOffset savedAt)
    {
        var date = EntryDate(savedAt);
        return DifficultyBadge.For(logDifficulty) is { } badge
            ? Strings.Current.Format("OwnEntryWithDifficulty", ("difficulty", badge.Title), ("date", date))
            : Strings.Current.Format(nameof(OwnEntry), ("date", date));
    }

    // --- The source line and the vote row (release 1.3.0, spec B) ---
    /// <summary><c>Ekleyen: {name}</c>: a community code a player added.</summary>
    public static string SourceAdded(string name) => Strings.Current.Format(nameof(SourceAdded), (nameof(name), name));
    /// <summary><c>Topluluk arşivi</c>: a community code from the base archive.</summary>
    public static string SourceArchive => Strings.Current.Get(nameof(SourceArchive));
    /// <summary>The check button's accessible name.</summary>
    public static string VoteUp => Strings.Current.Get(nameof(VoteUp));
    /// <summary>The cross button's accessible name.</summary>
    public static string VoteDown => Strings.Current.Get(nameof(VoteDown));

    // --- Veriler (Task 10) ---
    public static string ColTrial => Strings.Current.Get(nameof(ColTrial));
    public static string ColSeed => Strings.Current.Get(nameof(ColSeed));
    public static string ColCode => Strings.Current.Get(nameof(ColCode));
    public static string ColDate => Strings.Current.Get(nameof(ColDate));
    public static string Import => Strings.Current.Get(nameof(Import));
    /// <summary>The Veriler page's import row: importing is done by hand by Kadrxy (everyone's files differ), so the row says
    /// whom to contact and its button opens the server's contact address.</summary>
    public static string ImportContact => Strings.Current.Get(nameof(ImportContact));
    public static string ContactOwner => Strings.Current.Get(nameof(ContactOwner));
    public static string ContactFailed => Strings.Current.Get(nameof(ContactFailed));
    public static string DeleteAll => Strings.Current.Get(nameof(DeleteAll));
    public static string DeleteAllNote => Strings.Current.Get(nameof(DeleteAllNote));
    public static string DeleteOne => Strings.Current.Get(nameof(DeleteOne));
    public static string Empty => Strings.Current.Get(nameof(Empty));
    public static string ConfirmDeleteAll => Strings.Current.Get(nameof(ConfirmDeleteAll));

    public static string ConfirmDelete(string trialName, string seedLabel) =>
        Strings.Current.Format(nameof(ConfirmDelete), (nameof(trialName), trialName), (nameof(seedLabel), seedLabel));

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
    public static string PosterKnown(string seedLabel) => Strings.Current.Format(nameof(PosterKnown), (nameof(seedLabel), seedLabel));
    public static string PosterEntry(string seedLabel) => Strings.Current.Format(nameof(PosterEntry), (nameof(seedLabel), seedLabel));

    /// <summary>The code section's subtitle without a seed in the log: the section is a notepad for the run.</summary>
    public static string PosterNotes => Strings.Current.Get(nameof(PosterNotes));
    public static string FileSeedNo(string label) => Strings.Current.Format(nameof(FileSeedNo), (nameof(label), label));

    // --- Last trial under the scene text (stage 3) ---
    public static string LastTrialLabel => Strings.Current.Get(nameof(LastTrialLabel));
    public static string LastTrialNothingToShare => Strings.Current.Get(nameof(LastTrialNothingToShare));
    public static string LastTrialNoCode => Strings.Current.Get(nameof(LastTrialNoCode));
    public static string ShowLastTrial => Strings.Current.Get(nameof(ShowLastTrial));
    public static string Back => Strings.Current.Get(nameof(Back));

    public static string LastTrialSummary(string title, string seedLabel) =>
        Strings.Current.Format(nameof(LastTrialSummary), (nameof(title), title), (nameof(seedLabel), seedLabel));
    public static string LastTrialCode(string code) => Strings.Current.Format(nameof(LastTrialCode), (nameof(code), code));

    // --- No-code trials, mirror mode, Win the Truth, Beguile the Children ---
    public static string NoCodeTitle => Strings.Current.Get(nameof(NoCodeTitle));
    public static string NoCodeLine => Strings.Current.Get(nameof(NoCodeLine));
    public static string SoonTitle => Strings.Current.Get(nameof(SoonTitle));
    public static string SoonLine => Strings.Current.Get(nameof(SoonLine));
    public static string Candidates(int count) => Strings.Current.Format(nameof(Candidates), (nameof(count), count));
    public static string CandidatesNone => Strings.Current.Get(nameof(CandidatesNone));
    public static string CandidatesFound => Strings.Current.Get(nameof(CandidatesFound));
    public static string CandidatesRef(string label) => Strings.Current.Format(nameof(CandidatesRef), (nameof(label), label));
    public static string CandidatesPickAmber => Strings.Current.Get(nameof(CandidatesPickAmber));
    public static string CandidatesMore => Strings.Current.Get(nameof(CandidatesMore));
    public static string NoSeed => Strings.Current.Get(nameof(NoSeed));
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

    public static string IslandHint => Strings.Current.Get(nameof(IslandHint));

    // The Düzen tab (Ayarlar): the miniature's two blocks, the panel's switch and the reset button.
    public static string SettingsLayout => Strings.Current.Get(nameof(SettingsLayout));
    public static string LayoutIsland => Strings.Current.Get(nameof(LayoutIsland));
    public static string LayoutPanel => Strings.Current.Get(nameof(LayoutPanel));
    public static string LayoutRivals => Strings.Current.Get(nameof(LayoutRivals));
    public static string LayoutReset => Strings.Current.Get(nameof(LayoutReset));
    // The Hunt rivals and the match summary.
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

    public static string IslandSizeSetting => Strings.Current.Get(nameof(IslandSizeSetting));
    public static string PanelSizeSetting => Strings.Current.Get(nameof(PanelSizeSetting));
    public static string PanelPerRowSetting => Strings.Current.Get(nameof(PanelPerRowSetting));
    public static string PanelFlowSetting => Strings.Current.Get(nameof(PanelFlowSetting));
    public static string PanelFlowRows => Strings.Current.Get(nameof(PanelFlowRows));
    public static string PanelFlowColumns => Strings.Current.Get(nameof(PanelFlowColumns));
    public static string IslandSaved => Strings.Current.Get(nameof(IslandSaved));
    public static string IslandSavedChip => Strings.Current.Get(nameof(IslandSavedChip));
    public static string IslandSheetGrade => Strings.Current.Get(nameof(IslandSheetGrade));
    public static string IslandSheetTime => Strings.Current.Get(nameof(IslandSheetTime));
    public static string IslandSheetScore => Strings.Current.Get(nameof(IslandSheetScore));
    public static string IslandSheetCode => Strings.Current.Get(nameof(IslandSheetCode));
    public static string IslandSheetCandidates => Strings.Current.Get(nameof(IslandSheetCandidates));
    public static string IslandSheetDone => Strings.Current.Get(nameof(IslandSheetDone));
    public static string IslandSheetFailed => Strings.Current.Get(nameof(IslandSheetFailed));
    public static string IslandSheetLast => Strings.Current.Get(nameof(IslandSheetLast));
    public static string QuickKeysTaken => Strings.Current.Get(nameof(QuickKeysTaken));
    public static string RefPrompt => Strings.Current.Get(nameof(RefPrompt));
    public static string RefPlaceholder => Strings.Current.Get(nameof(RefPlaceholder));
    public static string RefInvalid => Strings.Current.Get(nameof(RefInvalid));
    public static string MirrorBadge => Strings.Current.Get(nameof(MirrorBadge));
    public static string MirrorToFlat => Strings.Current.Get(nameof(MirrorToFlat));
    public static string MirrorToMirrored => Strings.Current.Get(nameof(MirrorToMirrored));
    public static string TruthGroundFloor => Strings.Current.Get(nameof(TruthGroundFloor));
    public static string TruthUpperFloors => Strings.Current.Get(nameof(TruthUpperFloors));
    public static string TruthRound(int n) => Strings.Current.Format(nameof(TruthRound), (nameof(n), n));

    /// <summary>
    /// The active <c>TruthRound</c> pattern split at <c>{n}</c>, for the two-line round plaque: the text before the
    /// number (its first line) and the text after it (small, after the number).
    /// </summary>
    public static (string Before, string After) TruthRoundAround()
    {
        var pattern = Strings.Current.Get(nameof(TruthRound));
        var at = pattern.IndexOf("{n}", StringComparison.Ordinal);
        return at < 0 ? (pattern, "") : (pattern[..at], pattern[(at + "{n}".Length)..]);
    }

    /// <summary>
    /// The accessible name and tooltip of a Win the Truth entry card: <c>{room} · {sign name} · {digit}</c>, each
    /// missing part <see cref="Unknown"/>, and a card with no part at all just <see cref="Unknown"/>. The room is its
    /// key (any case; the name is a constant place name), the sign its key, the digit 1-9.
    /// </summary>
    public static string TruthEntryName(string? roomKey, string? signKey, int? digit)
    {
        var room = roomKey is null ? null : TruthCode.Room(roomKey)?.Name;
        var sign = signKey is not null && TruthCode.Signs.Contains(signKey) ? TruthSign(signKey) : null;
        var number = digit is >= 1 and <= 9 ? digit.Value.ToString(System.Globalization.CultureInfo.InvariantCulture) : null;
        if (room is null && sign is null && number is null) return Unknown;
        return (room ?? Unknown) + " · " + (sign ?? Unknown) + " · " + (number ?? Unknown);
    }

    /// <summary>The symbol's name from its key (<c>spades</c> gives <c>SymbolSpades</c>); the first letter is upper-cased invariantly.</summary>
    public static string BeguileSymbol(string key) => Strings.Current.Get("Symbol" + Capitalised(key));

    /// <summary>The decoder symbol's name from its key (<c>Triangle</c> gives <c>SymbolTriangle</c>; <c>Eye</c> and <c>Star</c> reuse the existing keys).</summary>
    public static string DecoderSymbol(string key) => Strings.Current.Get("Symbol" + key);

    /// <summary>The keypad's erase key (its accessible name and tooltip).</summary>
    public static string KeypadErase => Strings.Current.Get(nameof(KeypadErase));

    /// <summary>A place's name: English in every language.</summary>
    public static string Place(string key) => PlaceNames.English(key) ?? key;

    /// <summary>The sign's name from its key (<c>washhands</c> gives <c>SignWashhands</c>).</summary>
    public static string TruthSign(string key) => Strings.Current.Get("Sign" + Capitalised(key));

    static string Capitalised(string key) => key.Length == 0 ? key : char.ToUpperInvariant(key[0]) + key[1..];

    /// <summary>The active <c>LastTrialCode</c> pattern split at <c>{code}</c>: the text before and after the code.</summary>
    public static (string Before, string After) LastTrialCodeAround()
    {
        var pattern = Strings.Current.Get(nameof(LastTrialCode));
        var at = pattern.IndexOf("{code}", StringComparison.Ordinal);
        return at < 0 ? (pattern, "") : (pattern[..at], pattern[(at + "{code}".Length)..]);
    }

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
    public static string UpdateAvailable(string version) => Strings.Current.Format(nameof(UpdateAvailable), (nameof(version), version));
    public static string UpdateDownload => Strings.Current.Get(nameof(UpdateDownload));
    public static string UpdateDownloading(string version) => Strings.Current.Format(nameof(UpdateDownloading), (nameof(version), version));
    public static string UpdateReady(string version) => Strings.Current.Format(nameof(UpdateReady), (nameof(version), version));
    public static string UpdateRestart => Strings.Current.Get(nameof(UpdateRestart));
    // Ayarlar > Kısayollar: the tab, the three actions' names, the keycap while it captures and the four refusals. A chord's text is data.
    public static string SettingsKeys => Strings.Current.Get(nameof(SettingsKeys));
    public static string KeyHide => Strings.Current.Get(nameof(KeyHide));
    public static string KeyInfo => Strings.Current.Get(nameof(KeyInfo));
    public static string KeyQuick => Strings.Current.Get(nameof(KeyQuick));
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
    public static string CommunityCount(int count) => Strings.Current.Format(nameof(CommunityCount), (nameof(count), count));
    public static string AccountLine(string name) => Strings.Current.Format(nameof(AccountLine), (nameof(name), name));
    public static string SignOut => Strings.Current.Get(nameof(SignOut));
    public static string ProfileLabel => Strings.Current.Get(nameof(ProfileLabel));
    public static string ProfileInvalid => Strings.Current.Get(nameof(ProfileInvalid));
}
