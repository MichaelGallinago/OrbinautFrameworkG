using Framework.Audio;
using Framework.Player.Effects;
using Framework.Player.Enums;
using Framework.Rooms;
using Godot;

namespace Framework.Player;

public static class PlayerStatus
{
    private const int SkidSpawnStep = 4;
    private const int InvincibilityBlinkMask = 4;
    private const int SuperRingDrainInterval = 61;
    private const int FrameLimit = 36000;
    private const int BgmChannel = 0;

    public static void Update(PlayerNode player)
    {
        Game game = Game.Current;
        if (!game.AdvanceBaseStep) return;

        if (player.Animation == PlayerAnimation.Skid)
            if (player.SkidTimer++ % SkidSpawnStep == 0)
                Room.Current.SpawnObject<SkidDust>(player.SkidDustPrefab, player.Position.X,
                    player.Position.Y + player.RadiusY);

        if (player.Animation is PlayerAnimation.Duck or PlayerAnimation.GlideLand)
            player.DuckTimer++;
        else
            player.DuckTimer = 0;

        if (player.InvincibilityFrames > 0)
        {
            player.Modulate = new Color(player.Modulate.R, player.Modulate.G, player.Modulate.B,
                (player.InvincibilityFrames & InvincibilityBlinkMask) > 0 ? 1f : 0f);

            if (--player.InvincibilityFrames == 0)
                player.Modulate = new Color(player.Modulate.R, player.Modulate.G, player.Modulate.B);
        }

        if (player.ItemSpeedTimer > 0 && --player.ItemSpeedTimer == 0)
            RestartBgmOnItemExpiry(player, player.Sounds.BgmHighSpeed);

        if (player.ItemInvincibilityTimer > 0 && --player.ItemInvincibilityTimer == 0)
            RestartBgmOnItemExpiry(player, player.Sounds.BgmInvincibility);

        if (player.SuperTimer > 0)
            UpdateSuperStatus(player, game);

        if (game.FrameCounter == FrameLimit && player.PlayerIndex == 0)
            player.Kill();
    }

    public static void RestartBgm(PlayerNode player, AudioStream? defaultBgm = null)
    {
        AudioSystem? audio = Game.Current.Audio;
        if (audio is null) return;

        defaultBgm ??= Game.Current.Stage.BgmTrack;

        if (player.SuperTimer > 0)
            audio.PlayBgm(player.Sounds.SuperCharacterBgm);
        else if (player.ItemInvincibilityTimer > 0)
            audio.PlayBgm(player.Sounds.BgmInvincibility);
        else if (player.ItemSpeedTimer > 0)
            audio.PlayBgm(player.Sounds.BgmHighSpeed);
        else if (defaultBgm is not null)
            audio.PlayBgm(defaultBgm);
    }

    private static void UpdateSuperStatus(PlayerNode player, Game game)
    {
        if (player.Action == PlayerAction.Transform && --player.TransformTimer == 0)
        {
            player.State = PlayerState.Default;
            player.ResetSubstate();

            SuperStar star = Room.Current.SpawnObject<SuperStar>(player.SuperStarPrefab, player.Position.X,
                player.Position.Y);
            star.Player = player;
        }

        if (player.SuperTimer == 1)
        {
            if (--game.Session.PlayerRings <= 0)
            {
                game.Session.PlayerRings = 0;
                player.InvincibilityFrames = 1;
                player.SuperTimer = 0;

                AudioSystem? audio = game.Audio;
                bool isDrowning = audio is not null &&
                                  audio.GetBgmChannelStream(BgmChannel) == player.Sounds.BgmDrowning;
                if (!isDrowning)
                    RestartBgm(player, game.Stage.BgmTrack);
            }
            else
            {
                player.SuperTimer = SuperRingDrainInterval;
            }
        }
        else
        {
            player.SuperTimer--;
        }
    }

    private static void RestartBgmOnItemExpiry(PlayerNode player, AudioStream itemBgm)
    {
        Game game = Game.Current;
        AudioSystem? audio = game.Audio;
        if (audio is null) return;

        bool isItemBgm = audio.GetBgmChannelStream(BgmChannel) == itemBgm;
        if (!isItemBgm && audio.IsBgmPlaying()) return;

        RestartBgm(player, game.Stage.BgmTrack);
    }
}
