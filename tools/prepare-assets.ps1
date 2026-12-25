param([string]$Publish = 'publish')

# Copies the bundled fonts, the locale files, the release notes (notes/updates.json), THIRD-PARTY-NOTICES.txt and ONLY the game art the app
# can request next to the published exe.
# Never touches <Publish>/TrialsOverlay.exe or server.txt.
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$fontSrc = Join-Path $root 'assets/fonts'
$localeSrc = Join-Path $root 'locales'
$notesSrc = Join-Path $root 'notes/updates.json'
$artSrc = Join-Path $root 'local/art'
if (-not [System.IO.Path]::IsPathRooted($Publish)) { $Publish = Join-Path $root $Publish }
$fontDst = Join-Path $Publish 'assets/fonts'
$artDst = Join-Path $Publish 'assets/art'
$localeDst = Join-Path $Publish 'assets/locales'
$notesDst = Join-Path $Publish 'assets/notes'

# Every ArtNames constant, every avatar ArtNames.PlayerIcon(n) returns (player_icon_00 to player_icon_76, a reviewed
# extension of release 1.3.0), then every name ArtNames.Photo(id) returns for the catalog's trial ids.
# A new art name in ArtNames must be added here (a test checks this list against the code).
$artNames = @(
    'blackveil_medium', 'list_background_double', 'photo_Frame', 'clip',
    'tag_base', 'state_digit_base', 'base_button', 'levekup_stamp',
    'variator_standard', 'variator_psychosurgery', 'copy', 'objective_ping',
    'item_timeextender', 'tag_delete', 'base_menu_relapse_02',
    'base_menu_slide', 'program_sticker', 'Newspaper_paper01', 'scratches_tape_06',
    'catalog_texture_grainy_01',
    'cursor', 'cursor_pressed', 'objective_tv', 'custo_cell_poster',
    'cluesmall_heart', 'custo_playericon', 'objectif_Interact', 'tag_inprogress',
    'objective_checkmark', 'tag_save', 'group', 'objectif_targetpractice',
    'avatar_generic', 'tag_unlock_relapse',
    'player_icon_00', 'player_icon_01', 'player_icon_02', 'player_icon_03', 'player_icon_04', 'player_icon_05', 'player_icon_06', 'player_icon_07',
    'player_icon_08', 'player_icon_09', 'player_icon_10', 'player_icon_11', 'player_icon_12', 'player_icon_13', 'player_icon_14', 'player_icon_15',
    'player_icon_16', 'player_icon_17', 'player_icon_18', 'player_icon_19', 'player_icon_20', 'player_icon_21', 'player_icon_22', 'player_icon_23',
    'player_icon_24', 'player_icon_25', 'player_icon_26', 'player_icon_27', 'player_icon_28', 'player_icon_29', 'player_icon_30', 'player_icon_31',
    'player_icon_32', 'player_icon_33', 'player_icon_34', 'player_icon_35', 'player_icon_36', 'player_icon_37', 'player_icon_38', 'player_icon_39',
    'player_icon_40', 'player_icon_41', 'player_icon_42', 'player_icon_43', 'player_icon_44', 'player_icon_45', 'player_icon_46', 'player_icon_47',
    'player_icon_48', 'player_icon_49', 'player_icon_50', 'player_icon_51', 'player_icon_52', 'player_icon_53', 'player_icon_54', 'player_icon_55',
    'player_icon_56', 'player_icon_57', 'player_icon_58', 'player_icon_59', 'player_icon_60', 'player_icon_61', 'player_icon_62', 'player_icon_63',
    'player_icon_64', 'player_icon_65', 'player_icon_66', 'player_icon_67', 'player_icon_68', 'player_icon_69', 'player_icon_70', 'player_icon_71',
    'player_icon_72', 'player_icon_73', 'player_icon_74', 'player_icon_75', 'player_icon_76',
    'cluesmall_crown', 'cluesmall_club', 'cluesmall_spades', 'cluesmall_diamond',
    'cluesmall_star', 'cluesmall_eye', 'cluesmall_moon', 'cluesmall_fire',
    'cluesmall_bunny', 'variator_mirrorworld', 'wtt_symbol_sleep', 'wtt_symbol_apple',
    'wtt_symbol_book', 'wtt_symbol_cleaning', 'wtt_symbol_dumbbells', 'wtt_symbol_water',
    'wtt_symbol_sharing', 'wtt_symbol_washhands', 'wtt_symbol_brushteeth',
    'decoder_triangle', 'decoder_skull', 'decoder_spiral', 'decoder_sun', 'decoder_star',
    'variator_badtrip', 'variator_badtrip2', 'variator_bleeding', 'variator_blocked_door',
    'variator_blooddonations', 'variator_bombstrapped', 'variator_breaktv', 'variator_coldmines',
    'variator_coldsnap', 'variator_coldtrial', 'variator_collectfromcorpses', 'variator_collectgifts',
    'variator_collectpendants', 'variator_collectposters', 'variator_collectrats', 'variator_damagedisablerigs',
    'variator_damagerestartrigs', 'variator_deepburn', 'variator_doorbarricaded', 'variator_doorpadlocked',
    'variator_enemy01', 'variator_enemy02', 'variator_exitrush', 'variator_explosivemines',
    'variator_findtheradio', 'variator_findtheschematics', 'variator_findthetelevision_amelia', 'variator_firemines',
    'variator_firetraps', 'variator_flamethrowertraps', 'variator_franco', 'variator_glassdamage',
    'variator_healthsickness', 'variator_highdensity', 'variator_hunt', 'variator_immersion',
    'variator_inventory_minus1', 'variator_inventory_minus2', 'variator_jaeger', 'variator_kresstime',
    'variator_lesshidespot', 'variator_levelone', 'variator_liliya', 'variator_limiteditems',
    'variator_lockedcontainer', 'variator_lowenemydensity', 'variator_mandatorysecondary', 'variator_morepitchers',
    'variator_morepushers', 'variator_nauseatraps', 'variator_nointel', 'variator_noitems',
    'variator_norigupgrades', 'variator_norun', 'variator_notechnicals', 'variator_noupgrades',
    'variator_permahallucination', 'variator_permanentdamage', 'variator_primeassettraps', 'variator_primeroulette',
    'variator_primetime', 'variator_psychosishard', 'variator_rigs_extendedcooldown', 'variator_rigsoncorpses',
    'variator_rollinggates', 'variator_rollinggates_sound', 'variator_rollinggates_toaster', 'variator_secondary_collectlargeevidence',
    'variator_secondary_decryptbroadcast', 'variator_securitycameras', 'variator_soundtraps', 'variator_together',
    'variator_traps', 'variator_voicedisturbance',
    'variator_bundle_npc', 'variator_bundle_trap', 'variator_bundle_trap2',
    'photo_FP_Trial', 'photo_FPB_MT01', 'photo_FPB_MT02', 'photo_FPB_MT03',
    'photo_FPC_MT01', 'photo_FPC_MT02', 'photo_FPI_MT01', 'photo_FPI_MT02',
    'photo_CH_Trial', 'photo_CHA_MT01', 'photo_CHA_MT02', 'photo_CHA_MT03',
    'photo_CHJ_MT01', 'photo_CHJ_MT02', 'photo_CHJ_MT03', 'photo_PS_Trial',
    'photo_PSA_MT01', 'photo_PSB_MT01', 'photo_PSB_MT02', 'photo_PSB_MT03',
    'photo_PSO_MT01', 'photo_PSO_MT02', 'photo_OR_Trial', 'photo_ORS_MT01',
    'photo_ORS_MT02', 'photo_ORS_MT03', 'photo_ORI_MT01', 'photo_ORI_MT02',
    'photo_MH_Trial', 'photo_MHS_MT01', 'photo_MHS_MT02', 'photo_MHS_MT03',
    'photo_MHS_MT04', 'photo_SR_Trial', 'photo_SRR_MT01', 'photo_SRR_MT02',
    'photo_SRR_MT03', 'photo_TF_Trial', 'photo_TFS_MT01', 'photo_TFS_MT02',
    'photo_TFS_MT03', 'photo_TFW_MT01', 'photo_TFW_MT02', 'photo_TFW_MT03',
    'photo_DT_Trial', 'photo_DRS_MT01', 'photo_DRS_MT02', 'photo_DTS_MT03',
    'photo_SM_Trial', 'photo_SMC_MT01', 'photo_SMC_MT02', 'photo_SMC_MT03',
    'photo_RE_Trial', 'photo_RES_MT01', 'photo_RES_MT02', 'photo_PF_Trial',
    'photo_TS_Trial', 'photo_TSR_MT01', 'photo_TSR_MT02', 'photo_AET_MT01',
    'photo_PFC_MT01', 'photo_RES_MT03', 'photo_BL_Trial'
)

# Murkoff logos: never bundled, even if the list above ever named one (second safety net).
$skip = @('paper_note', 'item_stamp', 'murkoff_stamp')

New-Item -ItemType Directory -Force -Path $fontDst, $artDst, $localeDst, $notesDst | Out-Null

$fonts = @(Get-ChildItem -Path $fontSrc -File)
foreach ($f in $fonts) { Copy-Item -LiteralPath $f.FullName -Destination $fontDst -Force }

$locales = @(Get-ChildItem -Path $localeSrc -Filter '*.json' -File)
foreach ($f in $locales) { Copy-Item -LiteralPath $f.FullName -Destination $localeDst -Force }

# The release notes of the Notlar page: exactly this one file, nothing else from notes/.
Copy-Item -LiteralPath $notesSrc -Destination $notesDst -Force

# Lucide's ISC notice for the modifier symbols (THIRD-PARTY-NOTICES.txt at the repo root) goes next to the art.
$notices = Join-Path $root 'THIRD-PARTY-NOTICES.txt'
Copy-Item -LiteralPath $notices -Destination (Join-Path $Publish 'assets') -Force

$copied = 0
$missing = @()
foreach ($name in $artNames) {
    if ($skip -contains $name) { continue }
    $file = Join-Path $artSrc ($name + '.webp')
    if (-not (Test-Path -LiteralPath $file -PathType Leaf)) { $file = Join-Path $artSrc ($name + '.png') }
    if (Test-Path -LiteralPath $file -PathType Leaf) {
        Copy-Item -LiteralPath $file -Destination $artDst -Force
        $copied++
    }
    else { $missing += $name }
}

Write-Host "fonts: $($fonts.Count) -> $fontDst"
Write-Host "locales: $($locales.Count) -> $localeDst"
Write-Host "notes: 1 -> $notesDst"
Write-Host "art: $copied of $($artNames.Count) -> $artDst"
if ($missing.Count -gt 0) { Write-Host "art not found ($($missing.Count)): $($missing -join ', ')" }
