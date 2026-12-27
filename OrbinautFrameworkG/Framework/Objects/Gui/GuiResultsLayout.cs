using Framework.Animations;
using Framework.Localization;
using Framework.Player.Enums;
using Godot;

namespace Framework.Objects.Gui;

public static class GuiResultsLayout
{
    public const int LargeFontSize = 16;
    private const int DefaultFontSize = 11;

    private static readonly StringName FontThemeName = "font";
    private static readonly StringName FontSizeThemeName = "font_size";

    public static string GetCharacterText(PlayerCharacter character) => character switch
    {
        PlayerCharacter.Tails => Loc.Character.Tails,
        PlayerCharacter.Knuckles => Loc.Character.Knuckles,
        PlayerCharacter.Amy => Loc.Character.Amy,
        _ => Loc.Character.Sonic
    };

    public static void ConfigureLabel(Label label, Font? font, int fontSize = 0)
    {
        if (font is null) return;

        label.AddThemeFontOverride(FontThemeName, font);

        if (fontSize > 0)
            label.AddThemeFontSizeOverride(FontSizeThemeName, fontSize);
    }

    public static void ConfigureLineLabel(Label label, Font? font)
    {
        label.HorizontalAlignment = HorizontalAlignment.Center;

        if (font is null) return;

        label.AddThemeFontOverride(FontThemeName, font);
        label.AddThemeFontSizeOverride(FontSizeThemeName, LargeFontSize);
    }

    public static void ConfigureIcon(Sprite2D icon, SpriteFrames? frames, int frame = 0)
    {
        switch (frames)
        {
            case null: return;
            case OriginSpriteFrames origin: icon.Offset = origin.CenterOffset; break;
        }

        if (frame == 0 && icon.Texture is not null) return;

        int count = frames.GetFrameCount(Animator.DefaultAnimationName);
        icon.Texture = count > 0
            ? frames.GetFrameTexture(Animator.DefaultAnimationName, Math.Clamp(frame, 0, count - 1))
            : null;
    }

    public static void ConfigureText(Label label, Font? font, int fontSize = DefaultFontSize)
    {
        label.HorizontalAlignment = HorizontalAlignment.Right;

        if (font is null) return;

        label.AddThemeFontOverride(FontThemeName, font);
        label.AddThemeFontSizeOverride(FontSizeThemeName, fontSize);
    }

    public static void SetIconFrame(Sprite2D? icon, SpriteFrames? frames, int frame)
    {
        if (icon is null || frames is null) return;

        int count = frames.GetFrameCount(Animator.DefaultAnimationName);
        if (count == 0) return;

        Texture2D? texture = frames.GetFrameTexture(Animator.DefaultAnimationName, Math.Clamp(frame, 0, count - 1));
        if (texture is null) return;

        if (icon.Texture != texture)
            icon.Texture = texture;

        if (frames is OriginSpriteFrames origin)
            icon.Offset = origin.CenterOffset;
    }

    public static void PositionIcon(Sprite2D? icon, float x, float y) => icon?.Position = new Vector2(x, y);
}
