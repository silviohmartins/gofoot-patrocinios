using Godot;

namespace GoFootPatrocinios.Core;

/// <summary>
/// Helpers de estilização compartilhados alinhados à paleta nativa do GoFoot (UiTheme).
/// </summary>
internal static class SponsorUiStyle
{
    public static readonly Color PrimaryBg = new(0.14f, 0.48f, 0.30f);
    public static readonly Color PrimaryHover = new(0.18f, 0.58f, 0.36f);
    public static readonly Color PrimaryBorder = new(0.32f, 0.80f, 0.52f);

    public static readonly Color DangerBg = new(0.55f, 0.16f, 0.18f);
    public static readonly Color DangerHover = new(0.68f, 0.20f, 0.22f);
    public static readonly Color DangerBorder = new(0.92f, 0.38f, 0.40f);

    public static readonly Color NeutralBg = new(0.15f, 0.18f, 0.23f);
    public static readonly Color NeutralHover = new(0.21f, 0.25f, 0.32f);
    public static readonly Color NeutralBorder = new(0.34f, 0.40f, 0.50f);

    public static StyleBoxFlat MakeBox(
        Color bg,
        Color border,
        int radius = 6,
        float padX = 12f,
        float padY = 6f,
        int borderWidth = 1)
    {
        return new StyleBoxFlat
        {
            BgColor = bg,
            BorderColor = border,
            BorderWidthLeft = borderWidth,
            BorderWidthTop = borderWidth,
            BorderWidthRight = borderWidth,
            BorderWidthBottom = borderWidth,
            CornerRadiusTopLeft = radius,
            CornerRadiusTopRight = radius,
            CornerRadiusBottomLeft = radius,
            CornerRadiusBottomRight = radius,
            ContentMarginLeft = padX,
            ContentMarginRight = padX,
            ContentMarginTop = padY,
            ContentMarginBottom = padY
        };
    }

    public static void StyleButton(Button button, Color bg, Color hover, Color border)
    {
        Color pressed = bg.Darkened(0.18f);
        Color disabledBg = new(0.16f, 0.18f, 0.22f, 0.65f);
        Color disabledBorder = new(0.28f, 0.31f, 0.36f, 0.65f);

        button.AddThemeStyleboxOverride("normal", MakeBox(bg, border));
        button.AddThemeStyleboxOverride("hover", MakeBox(hover, border.Lightened(0.12f)));
        button.AddThemeStyleboxOverride("pressed", MakeBox(pressed, border));
        button.AddThemeStyleboxOverride("focus", MakeBox(hover, border.Lightened(0.2f)));
        button.AddThemeStyleboxOverride("disabled", MakeBox(disabledBg, disabledBorder));

        button.AddThemeColorOverride("font_color", Colors.White);
        button.AddThemeColorOverride("font_hover_color", Colors.White);
        button.AddThemeColorOverride("font_pressed_color", Colors.White);
        button.AddThemeColorOverride("font_disabled_color", new Color(0.60f, 0.64f, 0.70f));
        button.MouseDefaultCursorShape = Control.CursorShape.PointingHand;
    }

    public static void StylePrimaryButton(Button button)
        => StyleButton(button, PrimaryBg, PrimaryHover, PrimaryBorder);

    public static void StyleDangerButton(Button button)
        => StyleButton(button, DangerBg, DangerHover, DangerBorder);

    public static void StyleNeutralButton(Button button)
        => StyleButton(button, NeutralBg, NeutralHover, NeutralBorder);
}
