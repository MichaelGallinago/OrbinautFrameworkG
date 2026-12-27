using System.Globalization;

namespace Framework.Objects.Gui;

/// <summary>
///     Formats and caches the stage HUD timer string.
/// </summary>
public sealed class GuiHudTimer
{
    private const int MaxDisplayTimerFrames = 35999;
    private const int MaxDisplayMinutes = 9;
    private const int MaxDisplaySubUnits = 59;
    private const int FramesPerMinute = 3600;
    private const int FramesPerSecond = 60;
    private const int CentisecondFrameStep = 3;
    private const int CentisecondStepValue = 5;
    private const int DecimalBase = 10;

    private readonly char[] _buffer = new char[16];

    private bool _lastCdTimer;
    private int _lastMilliseconds = -1;
    private int _lastMinutes = -1;
    private int _lastSeconds = -1;
    private int _lastTimer = -1;

    public string Text { get; private set; } = string.Empty;

    public void Update(int localTimer, bool cdTimer)
    {
        if (localTimer == _lastTimer && cdTimer == _lastCdTimer && !string.IsNullOrEmpty(Text)) return;

        int minutes = MaxDisplayMinutes;
        int seconds = MaxDisplaySubUnits;
        int milliseconds = MaxDisplaySubUnits;

        if (localTimer < MaxDisplayTimerFrames)
        {
            minutes = localTimer / FramesPerMinute;
            seconds = (localTimer - minutes * FramesPerMinute) / FramesPerSecond;
            milliseconds = localTimer % FramesPerSecond / CentisecondFrameStep * CentisecondStepValue;
        }

        if (cdTimer == _lastCdTimer && !string.IsNullOrEmpty(Text))
            if ((!cdTimer && minutes == _lastMinutes && seconds == _lastSeconds) ||
                (cdTimer && minutes == _lastMinutes && seconds == _lastSeconds && milliseconds == _lastMilliseconds))
            {
                _lastTimer = localTimer;
                return;
            }

        _lastTimer = localTimer;
        _lastCdTimer = cdTimer;
        _lastMinutes = minutes;
        _lastSeconds = seconds;
        _lastMilliseconds = milliseconds;

        Text = Format(minutes, seconds, milliseconds, cdTimer);
    }

    private string Format(int minutes, int seconds, int milliseconds, bool cdTimer)
    {
        Span<char> span = _buffer;
        int length = minutes.TryFormat(span, out int written, provider: CultureInfo.InvariantCulture) ? written : 0;
        if (!cdTimer)
        {
            span[length++] = ':';
            span[length++] = (char)('0' + seconds / DecimalBase);
            span[length++] = (char)('0' + seconds % DecimalBase);
        }
        else
        {
            span[length++] = '\'';
            span[length++] = (char)('0' + seconds / DecimalBase);
            span[length++] = (char)('0' + seconds % DecimalBase);
            span[length++] = ';';
            span[length++] = (char)('0' + milliseconds / DecimalBase);
            span[length++] = (char)('0' + milliseconds % DecimalBase);
        }

        return new string(span[..length]);
    }
}
