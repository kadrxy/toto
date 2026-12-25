using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using TrialsOverlay.Core;

namespace TrialsOverlay.App;

/// <summary>
/// A player's avatar badge (spec D, E): the bundled <c>player_icon_NN</c> (else <c>avatar_generic</c>), rounded, with the
/// chip under it as outlasttrialsstats.com draws it: the <c>tag_unlock_relapse</c> prestige tag with its number, then the
/// level (prestige 0 or none: the level alone; neither: no chip). The control is the avatar square; the chip hangs half
/// below it, so the caller leaves about a quarter of the size free underneath. From <see cref="BigSize"/> up the badge
/// has the large chip and a drop shadow; smaller ones stay flat, so a long list stays cheap to draw.
/// </summary>
public partial class PlayerBadge : UserControl
{
    /// <summary>The size from which the badge draws the large chip and its shadows.</summary>
    public const double BigSize = 48;

    // One frozen brush per avatar art, shared by every badge (a long list repeats the same few avatars). It is used only while it holds
    // the image Art holds now, so that a forgotten image (Art.ClearImages) is not kept beside its new one.
    static readonly Dictionary<string, ImageBrush> Pictures = new(StringComparer.Ordinal);

    public PlayerBadge()
    {
        InitializeComponent();
        TagImage.Source = Art.Image(ArtNames.TagUnlockRelapse);
    }

    /// <summary>A badge showing <paramref name="card"/> at <paramref name="size"/> px.</summary>
    public PlayerBadge(PlayerCard? card, double size) : this() => Show(card, size);

    /// <summary>Shows <paramref name="card"/> (null: the generic avatar, no chip) as a <paramref name="size"/> px square.</summary>
    public void Show(PlayerCard? card, double size)
    {
        Width = size;
        Height = size;
        Picture.Background = PictureFor(ArtNames.PlayerIcon(card?.Icon));
        var big = size >= BigSize;
        Shadow.Visibility = big ? Visibility.Visible : Visibility.Collapsed;

        var chip = PlayerChip.For(card);
        ChipHost.Visibility = chip is null ? Visibility.Collapsed : Visibility.Visible;
        if (chip is null) return;
        var tag = big ? 24.0 : 20.0;
        var pill = big ? 22.0 : 18.0;
        Chip.Height = tag;
        ChipHost.Margin = new Thickness(-40, 0, -40, -tag / 2);
        Pill.Height = pill;
        Pill.CornerRadius = new CornerRadius(pill / 2);
        Pill.Effect = big ? new DropShadowEffect { BlurRadius = 6, ShadowDepth = 2, Direction = 270, Opacity = 0.67, Color = Colors.Black } : null;
        PrestigeTag.Width = tag;
        PrestigeTag.Height = tag;
        PrestigeText.FontSize = big ? 10.5 : 9;
        LevelText.FontSize = big ? 12.5 : 10.5;

        PrestigeTag.Visibility = chip.Prestige is null ? Visibility.Collapsed : Visibility.Visible;
        PrestigeText.Text = chip.Prestige is { } prestige ? prestige.ToString(CultureInfo.InvariantCulture) : "";
        LevelText.Visibility = chip.Level is null ? Visibility.Collapsed : Visibility.Visible;
        LevelText.Text = chip.Level is { } level ? level.ToString(CultureInfo.InvariantCulture) : "";
        // The site's chip: 1 px before the tag and 7 (large: 9) after the level; the level alone sits evenly in the pill;
        // the tag alone (no level) needs no room after it.
        var after = big ? 9.0 : 7.0;
        PrestigeTag.Margin = new Thickness(0, 0, chip.Level is null ? 0 : 4, 0);
        ChipContent.Margin = chip.Prestige is null
            ? new Thickness(after + 1, 0, after + 1, 0)
            : new Thickness(2, 0, chip.Level is null ? 2 : after + 1, 0);
    }

    static Brush? PictureFor(string name)
    {
        if (Art.Image(name, ArtWidths.Icon) is not { } image) return null;
        if (Pictures.TryGetValue(name, out var cached) && ReferenceEquals(cached.ImageSource, image)) return cached;
        var brush = new ImageBrush(image) { Stretch = Stretch.UniformToFill };
        brush.Freeze();
        Pictures[name] = brush;
        return brush;
    }
}
