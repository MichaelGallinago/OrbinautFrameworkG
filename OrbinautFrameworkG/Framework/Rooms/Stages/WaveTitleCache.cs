using Framework.Utilities;
using Godot;

namespace Framework.Rooms.Stages;

public struct WaveTitleCache
{
    public const int PromptFontSize = 7;
    public const float TitleCharacterSpacing = 8f;
    private const float TitleWaveStepDegrees = 48f;
    private const float TitleWaveSpeed = 4f;
    private const float TitleWaveAmplitude = 2f;
    private const float TitleBaseY = 48f;

    private string? _cachedTitle;
    private string[]? _chars;
    private float[]? _charWidths;

    public void DrawTitle(
        CanvasItem canvas,
        Font font,
        string title,
        float centerX,
        int frameCounter,
        float extraOffsetX = 0f)
    {
        if (!string.Equals(_cachedTitle, title, StringComparison.Ordinal) || _chars is null || _charWidths is null)
        {
            _cachedTitle = title;
            _chars = new string[title.Length];
            _charWidths = new float[title.Length];
            for (var i = 0; i < title.Length; i++)
            {
                var character = title[i].ToString();
                _chars[i] = character;
                _charWidths[i] = font.GetStringSize(character, fontSize: PromptFontSize).X;
            }
        }

        float centerIndex = MathF.Round(_chars.Length * 0.5f);
        for (var i = 0; i < _chars.Length; i++)
        {
            float offsetX = (i - centerIndex) * TitleCharacterSpacing + extraOffsetX;
            float offsetY = MathG.OscillateY(
                0f,
                (frameCounter * TitleWaveSpeed + i * TitleWaveStepDegrees) * MathG.DegreesToRadians,
                TitleWaveAmplitude);
            var position = new Vector2(
                MathF.Floor(centerX + offsetX - _charWidths[i] * 0.5f),
                TitleBaseY + offsetY);
            canvas.DrawString(font, position, _chars[i], HorizontalAlignment.Left, -1, PromptFontSize, Colors.White);
        }
    }

    public static void DrawCentered(CanvasItem canvas, Font font, string text, float centerX, float y)
    {
        float textWidth = font.GetStringSize(text, fontSize: PromptFontSize).X;
        var position = new Vector2(MathF.Floor(centerX - textWidth * 0.5f), y);
        canvas.DrawString(font, position, text, HorizontalAlignment.Left, -1, PromptFontSize, Colors.White);
    }
}
