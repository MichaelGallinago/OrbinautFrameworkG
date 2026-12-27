using Framework.Background;
using Framework.Core;
using Framework.Deformation;
using Framework.Objects.Animals;
using Framework.Palette;
using Framework.Save;
using Framework.Utilities;
using Godot;

namespace Framework.Rooms.StageDirectors;

public sealed partial class StageDirectorTsz : StageDirector
{
    private const float VerticalParallaxFactor = 0.050847458f;
    private const float BackgroundDeformationFactor = -0.25f;
    private const float ForegroundDeformationFactor = -0.5f;
    private const int BackgroundDeformationZIndex = -1350;
    private const int ForegroundDeformationZIndex = -750;
    private const int ForegroundBackDeformationZIndex = -1100;
    private const int PaletteFlickerInterval = 6;
    private const int PaletteFlickerMinIndex = 1;
    private const int PaletteFlickerMaxIndex = 3;
    private const int PaletteFlickerTargetIndex = 7;

    private static readonly AnimalKind[] StageAnimals = [AnimalKind.Cucky, AnimalKind.Picky];

    private Room? _overscanRoom;
    private Parallax? _waterSurface;

    [Export] private AudioStream _bgmTrackTsz = null!;
    [Export] private Texture2D _playerPalette = null!;
    [Export] private Texture2D _playerPaletteB = null!;
    [Export] private Texture2D _levelPaletteA = null!;
    [Export] private Texture2D _levelPaletteB = null!;
    [Export] private Texture2D _objectPaletteB = null!;

    public ScreenDeformation? BackgroundDeformation { get; private set; }
    public ScreenDeformation? ForegroundDeformationBack { get; private set; }
    public ScreenDeformation? ForegroundDeformation { get; private set; }

    [Export] public Shader ScreenDeformationShader { get; set; } = null!;
    [Export] public Shader LayerDeformationShader { get; set; } = null!;

    public override void _ExitTree()
    {
        if (_overscanRoom is not null && IsInstanceValid(_overscanRoom))
            _overscanRoom.HorizontalOverscan = false;
        _overscanRoom = null;

        base._ExitTree();
    }

    public override void EarlyUpdatePost()
    {
        base.EarlyUpdatePost();

        Game game = Game.Current;
        if (game.State == GameState.StopAll) return;

        if (_waterSurface is not null && Room.HasCurrent && Room.Current.Water is not null)
            _waterSurface.SetScaleTargetY(Room.Current.Water.Position.Y);

        if (!game.AdvanceBaseStep || game.FrameCounter % PaletteFlickerInterval != 0) return;
        int randomIndex = GameRandom.Range(PaletteFlickerMinIndex, PaletteFlickerMaxIndex);
        game.Palette.SetIndex(PaletteSystem.MapLevel, [PaletteFlickerTargetIndex], randomIndex);
    }

    protected override void OnStageSetup()
    {
        SetupStage(
            "TRIAL STADIUM",
            Game.ActSingle,
            _bgmTrackTsz,
            StageAnimals,
            SaveData.GameProgressMax,
            "stage_tsz");

        SetupBackgrounds(VerticalParallaxFactor);

        Game game = Game.Current;

        SetupPalettes(game.Palette);
        Node roomRoot = Room.HasCurrent ? Room.Current : GetParent() ?? this;
        SetupDeformations(roomRoot, VerticalParallaxFactor);
    }

    private void SetupBackgrounds(float verticalFactor)
    {
        ConvertBackground(
            "Discs_1", 0.375f, verticalFactor, -0.100f, 0f, 0f);
        ConvertBackground(
            "Discs_2", 0.340f, verticalFactor, -0.025f, 0f, 0f);
        ConvertBackground(
            "Generators_Top", 0.300f, verticalFactor, 0f, 0f, 0f);
        ConvertBackground(
            "Generators_Bottom", 0.300f, verticalFactor, 0f, 0f, 0f);
        ConvertBackgroundScaled(
            "Sky", 0.305f, verticalFactor, 0f, 0f,
            0.2f, 8f, -1f, 0f);
        ConvertBackground(
            "Buildings", 0.225f, verticalFactor, 0f, 0f, 0f);
        ConvertBackground(
            "Wall", 0.125f, verticalFactor, 0f, 0f, 0f);
        ConvertBackgroundScaled(
            "Lights", 0.130f, verticalFactor, 0f, 0f,
            0.230f, 2f, -1f, 0f);
        ConvertBackgroundScaled(
            "Tubes", 0.280f, verticalFactor, 0f, 0f,
            0.750f, 8f, -1f, 0f);
        _waterSurface = ConvertBackgroundScaled(
            "Water_Surface", 0.300f, verticalFactor, 0f, 0f,
            1.000f, 1f, 1536f, 0f);
    }

    private void SetupDeformations(Node roomRoot, float verticalFactor)
    {
        if (Room.HasCurrent)
        {
            _overscanRoom = Room.Current;
            _overscanRoom.HorizontalOverscan = true;
        }

        BackgroundDeformation = new ScreenDeformation(
            ScreenDeformationShader,
            verticalFactor,
            BackgroundDeformationFactor,
            null,
            DeformationDataTable.LzBg,
            BackgroundDeformationZIndex);

        CanvasItem[] frontLayers =
            GetCanvasItems(roomRoot, "Tiles_Front", "Sprites_Front");
        CanvasItem[] backLayers =
            GetCanvasItems(roomRoot, "Tiles_Waterfalls", "Tiles_Back", "Sprites_Back");

        ForegroundDeformation = frontLayers.Length > 0
            ? new ScreenDeformation(
                LayerDeformationShader,
                1f,
                ForegroundDeformationFactor,
                null,
                DeformationDataTable.AizFgWater,
                ForegroundDeformationZIndex,
                frontLayers)
            : new ScreenDeformation(
                ScreenDeformationShader,
                1f,
                ForegroundDeformationFactor,
                null,
                DeformationDataTable.AizFgWater,
                ForegroundDeformationZIndex);

        if (backLayers.Length > 0)
            ForegroundDeformationBack = new ScreenDeformation(
                LayerDeformationShader,
                1f,
                ForegroundDeformationFactor,
                null,
                DeformationDataTable.AizFgWater,
                ForegroundBackDeformationZIndex,
                backLayers);

        bool deferred = !roomRoot.IsNodeReady();
        AttachDeformation(roomRoot, BackgroundDeformation, deferred);
        if (ForegroundDeformationBack is not null)
            AttachDeformation(roomRoot, ForegroundDeformationBack, deferred);
        AttachDeformation(roomRoot, ForegroundDeformation, deferred);
    }

    private static void AttachDeformation(Node roomRoot, Node child, bool deferred)
    {
        if (deferred)
            roomRoot.CallDeferred(Node.MethodName.AddChild, child);
        else
            roomRoot.AddChild(child);
    }

    private static CanvasItem[] GetCanvasItems(Node root, params ReadOnlySpan<string> names)
    {
        var buffer = new CanvasItem[names.Length];
        var count = 0;
        foreach (string name in names)
            if (FindLayerNode(root, name) is CanvasItem item)
                buffer[count++] = item;

        if (count == 0) return [];
        if (count == names.Length) return buffer;

        var result = new CanvasItem[count];
        Array.Copy(buffer, result, count);
        return result;
    }

    private void SetupPalettes(PaletteSystem palette)
    {
        palette.Load(PaletteSystem.MapObject, null, _objectPaletteB);
        palette.Load(PaletteSystem.MapPlayer, _playerPalette, _playerPaletteB);
        palette.Load(PaletteSystem.MapLevel, _levelPaletteA, _levelPaletteB);

        palette.SetRotation(PaletteSystem.MapLevel, [0, 1, 2, 3], 6, 1, 4);
        palette.SetRotation(PaletteSystem.MapLevel, [4], 8, 1, 6);
        palette.SetRotation(PaletteSystem.MapLevel, [5], 4, 1, 6);
        palette.SetRotation(PaletteSystem.MapLevel, [6], 12, 1, 15);

        ApplyLevelPalette("Colour");
        ApplyLevelPalette("Tubes");
        ApplyLevelPalette("Lights");
        ApplyLevelPalette("Wall");
        ApplyLevelPalette("Buildings");
        ApplyLevelPalette("Sky");
        ApplyLevelPalette("Generators_Bottom");
        ApplyLevelPalette("Generators_Top");
        ApplyLevelPalette("Discs_2");
        ApplyLevelPalette("Discs_1");
        ApplyLevelPalette("Water_Surface");
        ApplyLevelPalette("Tiles_Waterfalls");
        ApplyLevelPalette("Tiles_Back");
        ApplyLevelPalette("Sprites_Back");
        ApplyLevelPalette("Tiles_Front");
        ApplyLevelPalette("Sprites_Front");
        ApplyObjectPalette("Objects");
        ApplyObjectPalette("Water");
        EnsurePlayerPaletteMaterial();
    }
}
