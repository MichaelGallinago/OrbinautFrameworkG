using Framework.Animations;
using Framework.Rooms;
using Godot;
using ZLinq;

namespace Framework.Player.Debug;

/// <summary>
///     Provides cached preview textures and fallback prefab definitions for player debug mode.
/// </summary>
public static class PlayerDebugCatalog
{
    private static readonly Dictionary<PackedScene, DebugPreview?> PreviewCache = [];

    /// <summary>
    ///     Default debug spawn resource used when the active room does not provide debug spawn objects.
    /// </summary>
    public static DebugSpawnResource DefaultResource
    {
        get => field ??= new DebugSpawnResource();
        set;
    }

    /// <summary>
    ///     Default base prefabs used when the active room does not provide debug spawn objects.
    /// </summary>
    public static PackedScene[] DefaultPrefabs => DefaultResource.Objects;

    /// <summary>
    ///     Pre-caches preview textures for all default debug prefabs to avoid frame stalls during object cycling.
    /// </summary>
    public static void WarmUp()
    {
        PackedScene[] prefabs = DefaultPrefabs;
        foreach (PackedScene prefab in prefabs)
            _ = GetDebugPreview(prefab);
    }

    /// <summary>
    ///     Retrieves the cached preview texture and pivot settings for the specified debug prefab.
    /// </summary>
    public static DebugPreview? GetDebugPreview(PackedScene prefab)
    {
        if (PreviewCache.TryGetValue(prefab, out DebugPreview? cached)) return cached;

        Node instance = prefab.Instantiate();
        DebugPreview? preview = ExtractPreview(instance);
        instance.Free();

        PreviewCache[prefab] = preview;
        return preview;
    }

    private static DebugPreview? ExtractPreview(Node root)
    {
        foreach (Node node in root.DescendantsAndSelf())
            switch (node)
            {
                case IDebugFramesProvider { DebugFrames: not null } provider:
                {
                    DebugPreview? providerPreview = FromSpriteFrames(provider.DebugFrames);
                    if (providerPreview is not null) return providerPreview;
                    break;
                }
                case AnimatedSprite2D { SpriteFrames: not null } animatedSprite:
                {
                    DebugPreview? animatedPreview = FromSpriteFrames(animatedSprite.SpriteFrames);
                    if (animatedPreview is not null) return animatedPreview;
                    break;
                }
                case Sprite2D { Texture: not null } sprite:
                    return new DebugPreview(sprite.Texture, sprite.Offset, sprite.Centered);
            }

        return null;
    }

    private static DebugPreview? FromSpriteFrames(SpriteFrames frames)
    {
        if (!frames.HasAnimation(Animator.DefaultAnimationName) ||
            frames.GetFrameCount(Animator.DefaultAnimationName) == 0) return null;

        Texture2D? texture = frames.GetFrameTexture(Animator.DefaultAnimationName, 0);
        return texture is not null
            ? new DebugPreview(texture, OriginSpriteFrames.GetCenterOffset(frames))
            : null;
    }
}
