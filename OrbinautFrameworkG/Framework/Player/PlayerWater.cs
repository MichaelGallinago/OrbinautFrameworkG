using Framework.Objects.Bubble;
using Framework.Objects.ExplosionDust;
using Framework.Objects.Water;
using Framework.Player.Enums;
using Framework.Rooms;

namespace Framework.Player;

public static class PlayerWater
{
    private const int DrownAlertFirst = 1500;
    private const int DrownAlertSecond = 1200;
    private const int DrownAlertThird = 900;
    private const int DrownBgm = 720;
    private const int BgmChannel = 0;
    private const float EmergeVelocityYMax = -16f;
    private const float EmergeVelocityYDoubleMin = -4f;
    private const float DiveVelocityYMultiplier = 0.25f;
    private const float EmergeVelocityYMultiplier = 2f;

    public static void Update(PlayerNode player)
    {
        if (player.State == PlayerState.Death) return;

        Game game = Game.Current;
        float? waterLevel = Room.Current.WaterLevel;
        if (waterLevel is null) return;

        ShieldType shield = game.Session.GetPlayerShield(player.PlayerIndex);
        float level = waterLevel.Value;
        float y = (int)MathF.Floor(player.Position.Y);

        if (!player.IsUnderwater)
        {
            if (y < level) return;
            HandleDive(player, game, shield, level);
        }
        else if (y < level)
        {
            HandleEmerge(player, game, level);
            return;
        }

        UpdateAirTimer(player, game, shield);
    }

    private static void HandleDive(PlayerNode player, Game game, ShieldType shield, float level)
    {
        player.IsUnderwater = true;
        player.AirTimer = PlayerNode.AirTimerDefault;
        player.VelocityX *= 0.5f;
        player.VelocityY *= DiveVelocityYMultiplier;

        SetGravity(player);
        SpawnSplash(player, game, level);

        BubblesPlayer bubbles = Room.Current.SpawnObject<BubblesPlayer>(player.BubblesPrefab, 0f, 0f);
        bubbles.Player = player;

        if (shield is not (ShieldType.Fire or ShieldType.Lightning)) return;

        if (shield == ShieldType.Lightning)
            Room.Current.SpawnObject<WaterFlash>(player.WaterFlashPrefab, player.Position.X, player.Position.Y);
        else
            Room.Current.SpawnObject<ExplosionDustNode>(player.Position.X, level);

        game.Session.SetPlayerShield(player.PlayerIndex, ShieldType.None);
    }

    private static void HandleEmerge(PlayerNode player, Game game, float level)
    {
        player.IsUnderwater = false;

        SetGravity(player);
        SpawnSplash(player, game, level);

        if (player.Action == PlayerAction.Flight) game.Audio?.PlaySfx(player.Sounds.Flight);

        if (player.PlayerIndex == 0 &&
            game.Audio is not null &&
            game.Audio.GetBgmChannelStream(BgmChannel) == player.Sounds.BgmDrowning)
            player.RestartBgm(game.Stage.BgmTrack);

        if (game.Rules.PlayerPhysics <= PhysicsSet.S2 || player.VelocityY >= EmergeVelocityYDoubleMin)
            player.VelocityY *= EmergeVelocityYMultiplier;

        player.VelocityY = Math.Max(EmergeVelocityYMax, player.VelocityY);
    }

    private static void UpdateAirTimer(PlayerNode player, Game game, ShieldType shield)
    {
        if (shield == ShieldType.Bubble || !game.AdvanceBaseStep) return;

        if (player.AirTimer > 0)
            player.AirTimer--;

        switch (player.AirTimer)
        {
            case DrownAlertFirst:
            case DrownAlertSecond:
            case DrownAlertThird:
                if (player.PlayerIndex == 0) game.Audio?.PlaySfx(player.Sounds.Alert);
                break;

            case DrownBgm:
                if (player.PlayerIndex == 0) game.Audio?.PlayBgm(player.Sounds.BgmDrowning);
                break;

            case 0:
                game.Audio?.PlaySfx(player.Sounds.Drown);
                Drown(player);
                break;
        }
    }

    private static void Drown(PlayerNode player) =>
        PlayerDamage.EnterDeathState(player, PlayerAnimation.Drown, PlayerNode.ParameterGravityUnderwater, 0f);

    private static void SpawnSplash(PlayerNode player, Game game, float waterLevel)
    {
        if (player.VelocityY == 0f) return;

        if (player.State == PlayerState.ManualNoInteract || player.Action == PlayerAction.Climb ||
            player.IsTrueGlide() || player.CpuState == CpuState.Respawn) return;

        Room.Current.SpawnObject<WaterSplash>(player.WaterSplashPrefab, player.Position.X, waterLevel);
        game.Audio?.PlaySfx(player.Sounds.Splash);
    }

    private static void SetGravity(PlayerNode player)
    {
        if (player.Action != PlayerAction.Flight && !player.IsTrueGlide())
            player.ResetGravity();
    }
}
