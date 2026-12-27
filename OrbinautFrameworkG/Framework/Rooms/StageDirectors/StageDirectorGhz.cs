using Framework.Background;
using Framework.Camera;
using Framework.Network;
using Framework.Objects.Animals;
using Framework.Objects.LevelBound;
using Framework.Palette;
using Framework.Player.Enums;
using Godot;

namespace Framework.Rooms.StageDirectors;

public sealed partial class StageDirectorGhz : StageDirector
{
    public const int GameProgressGhz = 200;
    private const float DefaultLakeHeight = 104f;
    private const float BaseViewportHeight = 224f;

    private static readonly AnimalKind[] StageAnimals = [AnimalKind.Flicky, AnimalKind.Pocky];

    [Export] private AudioStream _bgmTrackGhz = null!;
    [Export] private Texture2D _playerPalette = null!;
    [Export] private Texture2D _levelPalette = null!;

    public override void OnRoomStart()
    {
        base.OnRoomStart();
        AdjustBoundTriggersForResolution();
    }

    /// <summary>
    ///     Configures Green Hill Zone with S1 physics (reverts to default on room exit), parallax layers, and palettes.
    /// </summary>
    protected override void OnStageSetup()
    {
        Game.Current.Rules.PlayerPhysics = PhysicsSet.S1;

        SetupStage(
            "GREEN HILL",
            0,
            _bgmTrackGhz,
            StageAnimals,
            GameProgressGhz,
            "stage_ghz");

        ConvertBackground(
            "Clouds_1", 0.375f, -0.03125f, -1f, 0f, 0f);
        ConvertBackground(
            "Clouds_2", 0.375f, -0.03125f, -0.5f, 0f, 0f);
        ConvertBackground(
            "Clouds_3", 0.375f, -0.03125f, -0.25f, 0f, 0f);
        ConvertBackground(
            "Mountains_1", 0.375f, -0.03125f, 0f, 0f, 0f);
        ConvertBackground(
            "Mountains_2", 0.5f, -0.03125f, 0f, 0f, 0f);

        Node? roomRoot = Room.HasCurrent ? Room.Current : null;
        float lakeHeight = (roomRoot is not null
            ? BackgroundRoot.Find(roomRoot)?.GetParallax("Lake")?.Height
            : null) ?? DefaultLakeHeight;
        ConvertBackgroundScaled(
            "Lake", 0.5f, -0.03125f, 0f, 0f,
            0.5f + (lakeHeight - 1f) / (lakeHeight * 2f), 1f, -1f, 0f);

        PaletteSystem palette = Game.Current.Palette;
        palette.Load(PaletteSystem.MapPlayer, _playerPalette);
        palette.Load(PaletteSystem.MapLevel, _levelPalette);
        palette.SetRotation(PaletteSystem.MapLevel, [0, 1, 2, 3], 6, 1, 4);

        ApplyLevelPalette("Mountains_2");
        ApplyLevelPalette("Lake");
        ApplyLevelPalette("Sprites_Back");
        ApplyLevelPalette("Chunks_Back");
        ApplyLevelPalette("Chunks_Front");
    }

    private static void AdjustBoundTriggersForResolution()
    {
        if (!Room.HasCurrent) return;
        View? referenceView = LanSession.IsActive
            ? Room.Current.GetView()
            : Room.Current.GetLocalView();
        float viewportHeight = referenceView?.Height ?? BaseViewportHeight;
        if (viewportHeight <= BaseViewportHeight) return;

        float heightDifference = MathF.Floor((viewportHeight - BaseViewportHeight) * 0.5f);
        int count = Room.Current.ObjectCount;
        for (var i = 0; i < count; i++)
        {
            if (Room.Current.GetObject(i) is not LevelBoundNode bound) continue;
            bound.Position = new Vector2(bound.Position.X,
                bound.Position.Y + heightDifference * MathF.Sign(bound.Scale.Y));
            bound.ApplyBounds(true);
        }
    }
}
