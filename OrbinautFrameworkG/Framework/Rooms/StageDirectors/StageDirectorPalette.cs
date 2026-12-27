using Framework.Background;
using Framework.Camera;
using Framework.Deformation;
using Framework.GameObjects;
using Framework.Objects.Water;
using Framework.Palette;
using Framework.Player;
using Framework.Shaders;
using Framework.Utilities;
using Godot;

namespace Framework.Rooms.StageDirectors;

/// <summary>
///     Manages indexed palette shader materials, layer node lookup cache, and visual bound updates.
/// </summary>
public static class StageDirectorPalette
{
    private static readonly Dictionary<string, Node> LayerCache = new(StringComparer.OrdinalIgnoreCase);
    private static readonly Dictionary<int, MaterialBinding> MaterialBindings = new();
    private static readonly Dictionary<Parallax, DedicatedMaterialBinding> DedicatedBindings = new();

    private static ulong _cachedLayerRootId;
    private static float _lastBoundY = 1f;
    private static int _lastUpdatedVersion = -1;

    public static ShaderMaterial? LevelPaletteMaterial => GetPaletteMaterial(PaletteSystem.MapLevel);
    public static ShaderMaterial? ObjectPaletteMaterial => GetPaletteMaterial(PaletteSystem.MapObject);
    public static ShaderMaterial? PlayerPaletteMaterial => GetPaletteMaterial(PaletteSystem.MapPlayer);

    public static void Reset()
    {
        MaterialBindings.Clear();
        DedicatedBindings.Clear();
        _lastBoundY = 1f;
        _lastUpdatedVersion = -1;
        ClearLayerCache();
    }

    public static Node? FindLayerNode(Node root, string name)
    {
        ulong rootId = root.GetInstanceId();
        string normalizedTarget = NormalizeLayerName(name);

        if (_cachedLayerRootId == rootId &&
            LayerCache.TryGetValue(normalizedTarget, out Node? cached) &&
            GodotObject.IsInstanceValid(cached))
            return cached;

        _cachedLayerRootId = rootId;
        LayerCache.Clear();
        PopulateLayerCache(root);

        if (LayerCache.TryGetValue(normalizedTarget, out cached) && GodotObject.IsInstanceValid(cached)) return cached;

        return FindLayerNodeFallback(root, normalizedTarget);
    }

    public static void ApplyLevelPalette(StageDirector director, string layerName) => ApplyLayerPalette(
        director.PaletteShader, layerName, PaletteSystem.MapLevel, EnsureLevelPaletteMaterial);

    public static void ApplyObjectPalette(StageDirector director, string layerName) => ApplyLayerPalette(
        director.PaletteShader, layerName, PaletteSystem.MapObject, EnsureObjectPaletteMaterial);

    public static ShaderMaterial EnsurePaletteMaterial(Shader paletteShader, int mapEntry)
    {
        if (MaterialBindings.TryGetValue(mapEntry, out MaterialBinding? binding))
            return binding.Material;

        binding = CreatePaletteBinding(paletteShader, mapEntry);
        MaterialBindings[mapEntry] = binding;
        return binding.Material;
    }

    public static void EnsurePlayerPaletteMaterial(Shader paletteShader)
    {
        ShaderMaterial material = EnsurePaletteMaterial(paletteShader, PaletteSystem.MapPlayer);

        if (Room.HasCurrent)
            foreach (PlayerNode player in Room.Current.Players)
            {
                player.Material = material;
                player.UseParentMaterial = false;
                if (player.Tails is null) continue;
                player.Tails.Material = material;
                player.Tails.UseParentMaterial = false;
            }

        if (Game.HasCurrent)
            Game.Current.Stage.GuiHud?.ApplyPalettes();
    }

    /// <summary>
    ///     Updates shader bound values and palette parameters for active stage materials.
    /// </summary>
    public static void UpdateVisuals()
    {
        PaletteSystem palette = Game.Current.Palette;
        View? view = Room.GetCurrentLocalView();
        if (view is not null)
        {
            float boundY = palette.GetNormalizedBoundY(view.PortHeight, view.FinalY, view.Height);
            if (!boundY.IsExactlyEqual(_lastBoundY))
            {
                _lastBoundY = boundY;
                foreach (MaterialBinding binding in MaterialBindings.Values)
                    binding.Material.SetShaderParameter(PaletteMultimapShaderParams.BoundY, boundY);
                foreach ((Parallax parallax, DedicatedMaterialBinding dedicated) in DedicatedBindings)
                    if (GodotObject.IsInstanceValid(parallax))
                        dedicated.Binding.Material.SetShaderParameter(PaletteMultimapShaderParams.BoundY, boundY);
            }
        }

        UpdatePaletteParameters();
    }

    public static bool IsLineScrollPaletteMaterial(Parallax parallax, ShaderMaterial material) =>
        DedicatedBindings.TryGetValue(parallax, out DedicatedMaterialBinding? dedicated) &&
        ReferenceEquals(dedicated.Binding.Material, material);

    public static bool TryRefreshParallaxMaterial(Parallax parallax)
    {
        if (DedicatedBindings.TryGetValue(parallax, out DedicatedMaterialBinding? existing))
        {
            if (parallax.UsesLineScrollShader) return true;

            DedicatedBindings.Remove(parallax);
            parallax.Material = GetPaletteMaterial(existing.MapEntry);
            parallax.UseParentMaterial = false;
            return true;
        }

        if (parallax.Material is not ShaderMaterial currentMaterial ||
            !TryFindSharedMapEntry(currentMaterial, out int mapEntry)) return false;
        if (!parallax.UsesLineScrollShader) return false;

        ShaderMaterial? material = EnsureDedicatedParallaxMaterial(parallax, mapEntry);
        if (material is null) return false;

        parallax.Material = material;
        parallax.UseParentMaterial = false;
        return true;
    }

    private static ShaderMaterial? GetPaletteMaterial(int mapEntry) =>
        MaterialBindings.TryGetValue(mapEntry, out MaterialBinding? binding) ? binding.Material : null;

    private static void ClearLayerCache()
    {
        LayerCache.Clear();
        _cachedLayerRootId = 0;
    }

    private static void PopulateLayerCache(Node node, bool isRoot = true)
    {
        string normalized = NormalizeLayerName(node.Name.ToString());
        LayerCache.TryAdd(normalized, node);

        if (!isRoot && ShouldSkipChildren(node)) return;

        int childCount = node.GetChildCount();
        for (var i = 0; i < childCount; i++)
            PopulateLayerCache(node.GetChild(i), false);
    }

    private static bool ShouldSkipChildren(Node node) =>
        node is not (BackgroundRoot or ScreenDeformation or CanvasGroup);

    private static Node? FindLayerNodeFallback(Node node, string normalizedTarget)
    {
        if (node is IGameObject) return null;

        string normalized = NormalizeLayerName(node.Name.ToString());
        if (normalized.Equals(normalizedTarget, StringComparison.OrdinalIgnoreCase))
        {
            LayerCache[normalized] = node;
            return node;
        }

        int childCount = node.GetChildCount();
        for (var i = 0; i < childCount; i++)
        {
            Node? found = FindLayerNodeFallback(node.GetChild(i), normalizedTarget);
            if (found is not null) return found;
        }

        return null;
    }

    private static string NormalizeLayerName(string name) =>
        name.Contains('_', StringComparison.Ordinal) ? name.Replace("_", string.Empty) : name;

    private static void ApplyLayerPalette(
        Shader paletteShader,
        string layerName,
        int mapEntry,
        Action<Shader> ensureMaterial)
    {
        Node? roomRoot = Room.HasCurrent ? Room.Current : null;
        if (roomRoot is null) return;

        BackgroundRoot.EnsureBuilt(roomRoot);

        Node? node = FindLayerNode(roomRoot, layerName);
        if (node is not CanvasItem canvasItem) return;

        ensureMaterial(paletteShader);
        if (canvasItem is Parallax parallax)
        {
            if (parallax.UsesLineScrollShader)
            {
                ShaderMaterial? dedicated = EnsureDedicatedParallaxMaterial(parallax, mapEntry);
                if (dedicated is not null)
                {
                    parallax.Material = dedicated;
                    parallax.UseParentMaterial = false;
                    return;
                }
            }

            DedicatedBindings.Remove(parallax);
        }

        canvasItem.Material = GetPaletteMaterial(mapEntry);
        canvasItem.UseParentMaterial = false;
    }

    private static ShaderMaterial? EnsureDedicatedParallaxMaterial(Parallax parallax, int mapEntry)
    {
        if (DedicatedBindings.TryGetValue(parallax, out DedicatedMaterialBinding? existing) &&
            existing.MapEntry == mapEntry)
            return existing.Binding.Material;

        Shader? shader = ResolveLineScrollPaletteShader();
        if (shader is null) return null;

        MaterialBinding binding = CreatePaletteBinding(shader, mapEntry);
        DedicatedBindings[parallax] = new DedicatedMaterialBinding(mapEntry, binding);
        return binding.Material;
    }

    private static Shader? ResolveLineScrollPaletteShader() =>
        Game.HasCurrent ? Game.Current.Catalog.ParallaxLineScrollPaletteShader : null;

    private static bool TryFindSharedMapEntry(ShaderMaterial material, out int mapEntry)
    {
        foreach ((int entry, MaterialBinding binding) in MaterialBindings)
        {
            if (!ReferenceEquals(binding.Material, material)) continue;
            mapEntry = entry;
            return true;
        }

        mapEntry = 0;
        return false;
    }

    private static void EnsureLevelPaletteMaterial(Shader paletteShader)
    {
        bool created = !MaterialBindings.ContainsKey(PaletteSystem.MapLevel);
        ShaderMaterial material = EnsurePaletteMaterial(paletteShader, PaletteSystem.MapLevel);
        if (!created || !Room.HasCurrent) return;

        for (var i = 0; i < Room.Current.ObjectCount; i++)
        {
            if (Room.Current.GetObject(i) is not Waterfall waterfall) continue;
            waterfall.Material = material;
            waterfall.UseParentMaterial = false;
        }
    }

    private static void EnsureObjectPaletteMaterial(Shader paletteShader) =>
        EnsurePaletteMaterial(paletteShader, PaletteSystem.MapObject);

    private static void UpdatePaletteParameters(bool force = false)
    {
        PaletteSystem palette = Game.Current.Palette;

        if (!force && palette.IndexVersion == _lastUpdatedVersion) return;
        _lastUpdatedVersion = palette.IndexVersion;

        foreach ((int mapEntry, MaterialBinding binding) in MaterialBindings)
        {
            var indicesVariant = default(Variant);
            var hasIndicesVariant = false;
            try
            {
                UpdateMaterialBinding(mapEntry, palette, binding, force, ref indicesVariant, ref hasIndicesVariant);

                foreach ((Parallax parallax, DedicatedMaterialBinding dedicated) in DedicatedBindings)
                    if (dedicated.MapEntry == mapEntry && GodotObject.IsInstanceValid(parallax))
                        UpdateMaterialBinding(
                            mapEntry, palette, dedicated.Binding, force, ref indicesVariant, ref hasIndicesVariant);
            }
            finally
            {
                if (hasIndicesVariant)
                    indicesVariant.Dispose();
            }
        }

        foreach ((Parallax parallax, DedicatedMaterialBinding dedicated) in DedicatedBindings)
        {
            if (MaterialBindings.ContainsKey(dedicated.MapEntry) || !GodotObject.IsInstanceValid(parallax))
                continue;

            var indicesVariant = default(Variant);
            var hasIndicesVariant = false;
            try
            {
                UpdateMaterialBinding(
                    dedicated.MapEntry, palette, dedicated.Binding, force, ref indicesVariant, ref hasIndicesVariant);
            }
            finally
            {
                if (hasIndicesVariant)
                    indicesVariant.Dispose();
            }
        }
    }

    private static MaterialBinding CreatePaletteBinding(Shader paletteShader, int mapEntry)
    {
        var material = new ShaderMaterial { Shader = paletteShader };
        material.SetShaderParameter(PaletteMultimapShaderParams.BoundY, _lastBoundY);
        var binding = new MaterialBinding(material);

        PaletteSystem? palette = Game.HasCurrent ? Game.Current.Palette : null;
        if (palette is not null)
        {
            var indicesVariant = default(Variant);
            var hasIndicesVariant = false;
            try
            {
                UpdateMaterialBinding(mapEntry, palette, binding, true, ref indicesVariant, ref hasIndicesVariant);
            }
            finally
            {
                if (hasIndicesVariant)
                    indicesVariant.Dispose();
            }
        }

        return binding;
    }

    private static void UpdateMaterialBinding(
        int mapEntry,
        PaletteSystem palette,
        MaterialBinding binding,
        bool force,
        ref Variant indicesVariant,
        ref bool hasIndicesVariant)
    {
        PaletteEntry? entry = palette.GetEntry(mapEntry);
        int entryVersion = entry?.Version ?? -1;
        int textureVersion = entry?.TextureVersion ?? -1;
        bool entryChanged = !ReferenceEquals(binding.Entry, entry);

        if (!force && !entryChanged && binding.IndexVersion == entryVersion && binding.TextureVersion == textureVersion)
            return;

        binding.Entry = entry;
        ShaderMaterial material = binding.Material;

        if (force || entryChanged || binding.IndexVersion != entryVersion)
        {
            binding.IndexVersion = entryVersion;
            if (!hasIndicesVariant)
            {
                int[] indices = entry?.Indices ?? PaletteLayer.IdentityIndices;
                indicesVariant = Variant.CreateFrom(indices.AsSpan());
                hasIndicesVariant = true;
            }

            material.SetShaderParameter(PaletteMultimapShaderParams.Indices, indicesVariant);
        }

        if (!force && !entryChanged && binding.TextureVersion == textureVersion) return;

        binding.TextureVersion = textureVersion;
        UpdateMaterialTextures(material, entry, binding, force);
    }

    private static void UpdateMaterialTextures(
        ShaderMaterial material,
        PaletteEntry? entry,
        MaterialBinding binding,
        bool force)
    {
        Texture2D textureA = entry?.TextureA ?? PaletteLayer.IdentityTexture;
        UpdateTextureSlot(
            material, textureA, ref binding.TextureA, PaletteMultimapShaderParams.TextureA, force);

        Texture2D textureB = entry?.TextureB ?? PaletteLayer.IdentityTexture;
        UpdateTextureSlot(
            material, textureB, ref binding.TextureB, PaletteMultimapShaderParams.TextureB, force);

        UpdateLookupSlot(
            material,
            entry?.LookupA ?? PaletteLookup.Empty,
            ref binding.LutA,
            ref binding.MaxProbesA,
            PaletteMultimapShaderParams.LutA,
            PaletteMultimapShaderParams.MaxProbesA,
            force);

        UpdateLookupSlot(
            material,
            entry?.LookupB ?? PaletteLookup.Empty,
            ref binding.LutB,
            ref binding.MaxProbesB,
            PaletteMultimapShaderParams.LutB,
            PaletteMultimapShaderParams.MaxProbesB,
            force);
    }

    private static void UpdateTextureSlot(
        ShaderMaterial material,
        Texture2D texture,
        ref Texture2D? cachedTexture,
        StringName textureParam,
        bool force)
    {
        if (!force && ReferenceEquals(cachedTexture, texture)) return;

        cachedTexture = texture;
        material.SetShaderParameter(textureParam, texture);
    }

    private static void UpdateLookupSlot(
        ShaderMaterial material,
        PaletteLookup lookup,
        ref Texture2D? cachedLut,
        ref int cachedMaxProbes,
        StringName lutParam,
        StringName maxProbesParam,
        bool force)
    {
        if (force || !ReferenceEquals(cachedLut, lookup.Texture))
        {
            cachedLut = lookup.Texture;
            material.SetShaderParameter(lutParam, lookup.Texture);
        }

        if (force || cachedMaxProbes != lookup.MaxProbes)
        {
            cachedMaxProbes = lookup.MaxProbes;
            material.SetShaderParameter(maxProbesParam, lookup.MaxProbes);
        }
    }

    private sealed class MaterialBinding(ShaderMaterial material)
    {
        public PaletteEntry? Entry;
        public int IndexVersion = -1;
        public Texture2D? LutA;
        public Texture2D? LutB;
        public int MaxProbesA = -1;
        public int MaxProbesB = -1;
        public Texture2D? TextureA;
        public Texture2D? TextureB;
        public int TextureVersion = -1;
        public ShaderMaterial Material { get; } = material;
    }

    private sealed class DedicatedMaterialBinding(int mapEntry, MaterialBinding binding)
    {
        public int MapEntry { get; } = mapEntry;
        public MaterialBinding Binding { get; } = binding;
    }
}
