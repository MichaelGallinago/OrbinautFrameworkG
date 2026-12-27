using Framework.Input;
using Godot;

namespace Framework.Objects.Gui;

public static class GuiResultsTally
{
    public const int SpeedX = 16;
    public const int LoadTimer = 40;
    public const int MoveTimer = 180;
    public const int PostTallyTimerTotal = 300;
    public const int PostTallyTimerOther = 180;
    public const int TotalBonusContinueThreshold = 10000;
    public const int ContinueTimerStart = 60;
    public const int ContinueTimerPlay = 20;
    private const int TallyStep = 100;
    private const int BeepIntervalFrames = 4;

    public static bool IsSkipPressed(Game game)
    {
        InputFrame pressed = game.Input.CheckPressed(0);
        return pressed.IsPressed(InputAction.Action1) || pressed.IsPressed(InputAction.Action2) ||
               pressed.IsPressed(InputAction.Action3) || pressed.IsPressed(InputAction.Start);
    }

    public static int CalculateTimeBonus(int stageTime) => stageTime switch
    {
        < 1800 => 50000,
        < 2700 => 10000,
        < 3600 => 5000,
        < 5400 => 4000,
        < 7200 => 3000,
        < 10800 => 2000,
        < 14400 => 1000,
        < 18000 => 500,
        _ => 0
    };

    public static void FastForward(ref int timeBonus, ref int ringBonus, ref int totalBonus, Game game)
    {
        game.Session.ScoreCount += timeBonus;
        game.Session.ScoreCount += ringBonus;
        totalBonus += timeBonus;
        totalBonus += ringBonus;
        timeBonus = 0;
        ringBonus = 0;
    }

    public static void StepTally(
        ref int timeBonus, ref int ringBonus, ref int totalBonus, Game game, AudioStream beepSound)
    {
        var changed = false;
        if (timeBonus > 0)
        {
            timeBonus -= TallyStep;
            totalBonus += TallyStep;
            game.Session.ScoreCount += TallyStep;
            changed = true;
        }

        if (ringBonus > 0)
        {
            ringBonus -= TallyStep;
            totalBonus += TallyStep;
            game.Session.ScoreCount += TallyStep;
            changed = true;
        }

        if (changed && game.FrameCounter % BeepIntervalFrames == 0)
            game.Audio?.PlaySfx(beepSound);
    }
}
