namespace TrialsOverlay.Core;

/// <summary>Names of the bundled game art files (without extension).</summary>
public static class ArtNames
{
    public const string BlackveilMedium = "blackveil_medium";
    public const string ListBackgroundDouble = "list_background_double";
    public const string PhotoFrame = "photo_Frame";
    public const string Clip = "clip";
    public const string TagBase = "tag_base";
    public const string StateDigitBase = "state_digit_base";
    public const string BaseButton = "base_button";
    public const string LevekupStamp = "levekup_stamp";
    public const string VariatorStandard = "variator_standard";
    public const string VariatorPsychosurgery = "variator_psychosurgery";
    public const string Copy = "copy";
    public const string ObjectivePing = "objective_ping";
    public const string ItemTimeExtender = "item_timeextender";
    public const string TagDelete = "tag_delete";
    public const string PageBackground = "base_menu_relapse_02";
    public const string BaseMenuSlide = "base_menu_slide";
    public const string ProgramSticker = "program_sticker";
    public const string NewspaperPaper = "Newspaper_paper01";
    public const string ScratchesTape = "scratches_tape_06";
    public const string Grain = "catalog_texture_grainy_01";

    // Stage 3b: the game's hand cursor (normal and pressed), then the icons of the title bar, Ayarlar and Emeği geçenler.
    public const string Cursor = "cursor";
    public const string CursorPressed = "cursor_pressed";
    public const string ObjectiveTv = "objective_tv";
    public const string CustoCellPoster = "custo_cell_poster";
    public const string CluesmallHeart = "cluesmall_heart";
    public const string CustoPlayerIcon = "custo_playericon";
    public const string ObjectifInteract = "objectif_Interact";
    public const string TagInProgress = "tag_inprogress";
    public const string ObjectiveCheckmark = "objective_checkmark";
    public const string TagSave = "tag_save";
    public const string ObjectifTargetPractice = "objectif_targetpractice";
    public const string Group = "group";

    // Release 1.3.0: a player's avatar (player_icon_00 to player_icon_76, else the generic one) and the prestige tag of its chip.
    public const string AvatarGeneric = "avatar_generic";
    public const string TagUnlockRelapse = "tag_unlock_relapse";
    public const int PlayerIconFirst = 0;
    public const int PlayerIconLast = 76;

    // Beguile the Children symbols, the mirror-mode icon and the Win the Truth sign tiles.
    public const string CluesmallCrown = "cluesmall_crown";
    public const string CluesmallClub = "cluesmall_club";
    public const string CluesmallSpades = "cluesmall_spades";
    public const string CluesmallDiamond = "cluesmall_diamond";
    public const string CluesmallStar = "cluesmall_star";
    public const string CluesmallEye = "cluesmall_eye";
    public const string CluesmallMoon = "cluesmall_moon";
    public const string CluesmallFire = "cluesmall_fire";
    public const string CluesmallBunny = "cluesmall_bunny";
    public const string VariatorMirrorWorld = "variator_mirrorworld";
    public const string WttSymbolSleep = "wtt_symbol_sleep";
    public const string WttSymbolApple = "wtt_symbol_apple";
    public const string WttSymbolBook = "wtt_symbol_book";
    public const string WttSymbolCleaning = "wtt_symbol_cleaning";
    public const string WttSymbolDumbbells = "wtt_symbol_dumbbells";
    public const string WttSymbolWater = "wtt_symbol_water";
    public const string WttSymbolSharing = "wtt_symbol_sharing";
    public const string WttSymbolWashhands = "wtt_symbol_washhands";
    public const string WttSymbolBrushteeth = "wtt_symbol_brushteeth";

    // The Decoder's symbols; the eye is the Beguile eye.
    public const string DecoderTriangle = "decoder_triangle";
    public const string DecoderSkull = "decoder_skull";
    public const string DecoderSpiral = "decoder_spiral";
    public const string DecoderSun = "decoder_sun";
    public const string DecoderStar = "decoder_star";

    /// <summary>The art name of a Decoder symbol key (Eye, Triangle, Skull, Spiral, Sun, Star).</summary>
    public static string DecoderSymbol(string key) =>
        key == "Eye" ? CluesmallEye : "decoder_" + key.ToLowerInvariant();

    /// <summary>The art name of a Beguile the Children symbol key (heart, crown, ...).</summary>
    public static string BeguileSymbol(string key) => "cluesmall_" + key;

    /// <summary>The art name of a Win the Truth sign key (sleep, apple, ...).</summary>
    public static string TruthSign(string key) => "wtt_symbol_" + key;

    /// <summary>
    /// The bundled avatar art of a player icon number: <c>player_icon_NN</c> (two digits) for
    /// <see cref="PlayerIconFirst"/> to <see cref="PlayerIconLast"/>, else (none, or a number the app does not bundle)
    /// <see cref="AvatarGeneric"/>.
    /// </summary>
    public static string PlayerIcon(int? icon) =>
        icon is { } n && n >= PlayerIconFirst && n <= PlayerIconLast
            ? "player_icon_" + n.ToString("00", System.Globalization.CultureInfo.InvariantCulture)
            : AvatarGeneric;

    /// <summary>The trial photo file name, or null when the trial has none.</summary>
    public static string? Photo(string trialId)
    {
        switch (trialId.ToUpperInvariant())
        {
            case "DTS_MT01": return "photo_DRS_MT01";
            case "DTS_MT02": return "photo_DRS_MT02";
            case "AET_MT02": return null;
        }
        return TrialCatalog.CanonicalId(trialId) is { } id ? "photo_" + id : null;
    }
}
