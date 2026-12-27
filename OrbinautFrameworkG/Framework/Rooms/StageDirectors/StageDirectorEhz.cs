using Framework.Background;
using Framework.Deformation;
using Framework.Objects.Animals;
using Framework.Palette;
using Framework.Player.Enums;
using Framework.Save;
using Godot;

namespace Framework.Rooms.StageDirectors;

public sealed partial class StageDirectorEhz : StageDirector
{
    private const float ScaleDivisor = 128f;
    private const float OceanDeformationSpeed = 0.125f;
    private const float Field1StartY = 16f;
    private const float DefaultField1Height = 15f;
    private const float DefaultField2Height = 18f;
    private const float DefaultField3Height = 45f;
    private const float DefaultField4Height = 34f;

    private static readonly AnimalKind[] StageAnimals = [AnimalKind.Flicky, AnimalKind.Ricky];

    [Export] private AudioStream _bgmTrackEhz = null!;
    [Export] private Texture2D _playerPalette = null!;
    [Export] private Texture2D _levelPalette = null!;

    /// <summary>
    ///     Configures Emerald Hill Zone with S2 physics (reverts to default on room exit), parallax layers,
    ///     and palettes.
    /// </summary>
    protected override void OnStageSetup()
    {
        Game.Current.Rules.PlayerPhysics = PhysicsSet.S2;

        SetupStage(
            "EMERALD HILL",
            0,
            _bgmTrackEhz,
            StageAnimals,
            SaveData.GameProgressMax,
            "stage_ehz");

        Node? roomRoot = Room.HasCurrent ? Room.Current : null;
        BackgroundRoot? backgroundRoot = roomRoot is not null ? BackgroundRoot.Find(roomRoot) : null;
        float field1Height = backgroundRoot?.GetParallax("Field_1")?.Height ?? DefaultField1Height;
        float field2Height = backgroundRoot?.GetParallax("Field_2")?.Height ?? DefaultField2Height;
        float field3Height = backgroundRoot?.GetParallax("Field_3")?.Height ?? DefaultField3Height;
        float field4Height = backgroundRoot?.GetParallax("Field_4")?.Height ?? DefaultField4Height;

        float field2StartY = field1Height + Field1StartY;
        float field3StartY = field2Height + field2StartY;
        float field4StartY = field3Height + field3StartY;
        float field4EndY = field4Height + field4StartY;

        ConvertBackground("Clouds", 0.015625f, 0f, 0f, 0f, 0f);
        Parallax? ocean = ConvertBackground(
            "Ocean", 0.015625f, 0f, 0f, 0f, 0f);
        ocean?.ConfigureDeformation(DeformationDataTable.Ehz, null, 0f, OceanDeformationSpeed);
        ConvertBackground("Hills_1", 0.0625f, 0f, 0f, 0f, 0f);
        ConvertBackground("Hills_2", 0.09375f, 0f, 0f, 0f, 0f);
        ConvertBackgroundScaled(
            "Field_1", Field1StartY / ScaleDivisor, 0f, 0f, 0f,
            (field2StartY - 1f) / ScaleDivisor, 1f, -1f, 0f);
        ConvertBackgroundScaled(
            "Field_2", field2StartY / ScaleDivisor, 0f, 0f, 0f,
            (field3StartY - 2f) / ScaleDivisor, 2f, -1f, 0f);
        ConvertBackgroundScaled(
            "Field_3", field3StartY / ScaleDivisor, 0f, 0f, 0f,
            (field4StartY - 3f) / ScaleDivisor, 3f, -1f, 0f);
        ConvertBackgroundScaled(
            "Field_4", field4StartY / ScaleDivisor, 0f, 0f, 0f,
            (field4EndY - 3f) / ScaleDivisor, 3f, -1f, 0f);

        PaletteSystem palette = Game.Current.Palette;
        palette.Load(PaletteSystem.MapPlayer, _playerPalette);
        palette.Load(PaletteSystem.MapLevel, _levelPalette);
        palette.SetRotation(PaletteSystem.MapLevel, [0, 1, 2, 3], 8, 1, 4);

        ApplyLevelPalette("Ocean");
        ApplyLevelPalette("Chunks_Back");
    }
}
