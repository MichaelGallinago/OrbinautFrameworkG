using Framework.Collision;
using Framework.Player.Animation;
using Framework.Player.Enums;
using Framework.Rooms;
using Godot;

namespace Framework.Core;

/// <summary>
///     Holds exported scene paths, prefabs, animation sets, and shared collision assets for <see cref="Game" />.
/// </summary>
[GlobalClass]
public sealed partial class GameCatalog : Resource
{
    [Export(PropertyHint.File, "*.tscn")] public string BootScene { get; set; } = string.Empty;
    [Export(PropertyHint.File, "*.tscn")] public string LevelSelectScene { get; set; } = string.Empty;
    [Export(PropertyHint.File, "*.tscn")] public string DevMenuScene { get; set; } = string.Empty;
    [Export(PropertyHint.File, "*.tscn")] public string SpecialStageScene { get; set; } = string.Empty;
    [Export(PropertyHint.File, "*.tscn")] public string StartRoomScene { get; set; } = string.Empty;
    [Export(PropertyHint.File, "*.tscn")] public string BonusStageScene { get; set; } = string.Empty;
    [Export] public AudioStream ExtraLifeBgm { get; set; } = null!;
    [Export] public PackedScene PlayerPrefab { get; set; } = null!;
    [Export] public PackedScene AudioPrefab { get; set; } = null!;
    [Export] public PackedScene FadeLayerPrefab { get; set; } = null!;
    [Export] public PackedScene VirtualControlsPrefab { get; set; } = null!;
    [Export] public SonicAnimationData SonicAnimations { get; set; } = null!;
    [Export] public TailsAnimationData TailsAnimations { get; set; } = null!;
    [Export] public KnucklesAnimationData KnucklesAnimations { get; set; } = null!;
    [Export] public AmyAnimationData AmyAnimations { get; set; } = null!;
    [Export] public DebugSpawnResource DefaultDebugSpawnResource { get; set; } = null!;
    [Export] public CollisionDatabase CollisionDatabase { get; set; } = null!;
    [Export] public PackedScene SavePrefab { get; set; } = null!;
    [Export] public PackedScene PausePrefab { get; set; } = null!;
    [Export] public PackedScene ViewPrefab { get; set; } = null!;
    [Export] public Shader ParallaxLineScrollShader { get; set; } = null!;
    [Export] public Shader ParallaxLineScrollPaletteShader { get; set; } = null!;

    /// <summary>
    ///     Returns the animation data resource corresponding to <paramref name="character" />.
    /// </summary>
    public PlayerAnimationData GetAnimationData(PlayerCharacter character) => character switch
    {
        PlayerCharacter.Sonic => SonicAnimations,
        PlayerCharacter.Tails => TailsAnimations,
        PlayerCharacter.Knuckles => KnucklesAnimations,
        PlayerCharacter.Amy => AmyAnimations,
        _ => SonicAnimations
    };
}
