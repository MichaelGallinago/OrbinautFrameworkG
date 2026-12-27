using System.Text;

namespace GameObjectGenerator;

public static class GameObjectVisualEmitter
{
    public static void EmitVisualMembers(
        StringBuilder sb, string indent, VisualKind visualKind, string coreMod, string animatorSetterMod)
    {
        switch (visualKind)
        {
            case VisualKind.AnimatedSprite: EmitAnimatedVisualMembers(sb, indent, coreMod); break;
            case VisualKind.Sprite: EmitSpriteVisualMembers(sb, indent, coreMod); break;
            default: EmitNode2DVisualMembers(sb, indent, coreMod, animatorSetterMod); break;
        }
    }

    private static void EmitAnimatedVisualMembers(StringBuilder sb, string indent, string coreMod)
    {
        sb.Append(indent).AppendLine("private StringName _cachedAnimation = Animator.DefaultAnimationName;");
        sb.Append(indent).AppendLine("private Rect2 _cachedBoundingBox;");
        sb.Append(indent).AppendLine("private int _cachedBoundingBoxFrame = -1;");
        sb.Append(indent).AppendLine("private Vector2 _cachedBoundingBoxPosition = new(float.NaN, float.NaN);");
        sb.Append(indent).AppendLine("private Vector2 _cachedBoundingBoxScale = new(float.NaN, float.NaN);");
        sb.Append(indent).AppendLine("private bool _cachedBoundingBoxValid;");
        sb.Append(indent).AppendLine("private TextureSizeCache _sizeCache;");
        sb.Append(indent).AppendLine("private Animator? _animator;");
        sb.AppendLine();
        sb.Append(indent).AppendLine("public Animator? ActiveAnimator => _animator;");
        sb.AppendLine();
        sb.Append(indent).AppendLine("public Animator Animator");
        sb.Append(indent).AppendLine("{");
        sb.Append(indent).AppendLine("    get");
        sb.Append(indent).AppendLine("    {");
        sb.Append(indent).AppendLine("        if (_animator is not null) return _animator;");
        sb.Append(indent).AppendLine("        _animator = new Animator(this);");
        sb.Append(indent).AppendLine("        _core.NotifyAnimatorChanged(this);");
        sb.Append(indent).AppendLine("        return _animator;");
        sb.Append(indent).AppendLine("    }");
        sb.Append(indent).AppendLine("}");
        sb.AppendLine();
        sb.Append(indent).AppendLine("public new StringName Animation");
        sb.Append(indent).AppendLine("{");
        sb.Append(indent).AppendLine("    get");
        sb.Append(indent).AppendLine("    {");
        sb.AppendLine("#if TOOLS");
        sb.Append(indent).AppendLine("        if (EngineState.IsEditor) return base.Animation;");
        sb.AppendLine("#endif");
        sb.Append(indent).AppendLine("        return _cachedAnimation;");
        sb.Append(indent).AppendLine("    }");
        sb.Append(indent).AppendLine("    set");
        sb.Append(indent).AppendLine("    {");
        sb.AppendLine("#if TOOLS");
        sb.Append(indent).AppendLine("        if (EngineState.IsEditor)");
        sb.Append(indent).AppendLine("        {");
        sb.Append(indent).AppendLine("            base.Animation = value;");
        sb.Append(indent).AppendLine("            return;");
        sb.Append(indent).AppendLine("        }");
        sb.AppendLine("#endif");
        sb.Append(indent).AppendLine("        _cachedAnimation = value.IsEmpty ? " +
                                     "Animator.DefaultAnimationName : value;");
        sb.Append(indent).AppendLine("        base.Animation = _cachedAnimation;");
        sb.Append(indent).AppendLine("        _cachedBoundingBoxValid = false;");
        sb.Append(indent).AppendLine("    }");
        sb.Append(indent).AppendLine("}");
        sb.AppendLine();
        sb.Append(indent).Append(coreMod).AppendLine(" void ReCreateCore()");
        sb.Append(indent).AppendLine("{");
        sb.Append(indent).AppendLine("    _sizeCache = default;");
        sb.Append(indent).AppendLine("    _cachedBoundingBoxValid = false;");
        sb.Append(indent).AppendLine("    _animator?.ResetFrames();");
        sb.Append(indent).AppendLine("}");
        sb.AppendLine();
        sb.Append(indent).Append(coreMod).AppendLine(" bool IsDrawnCore()");
        sb.Append(indent).AppendLine("{");
        sb.Append(indent).AppendLine("    if (!Visible) return false;");
        sb.Append(indent).AppendLine("    Texture2D? texture = SpriteFrames?.GetFrameTexture(" +
                                     "_cachedAnimation, Frame);");
        sb.Append(indent).AppendLine("    return texture is not null && GameObjectCore.IsDrawn(" +
                                     "Position, _sizeCache.Get(texture));");
        sb.Append(indent).AppendLine("}");
        sb.AppendLine();
        sb.Append(indent).Append(coreMod).AppendLine(" Rect2 GetSpriteRectCore()");
        sb.Append(indent).AppendLine("{");
        sb.Append(indent).AppendLine("    Vector2 position = Position;");
        sb.Append(indent).AppendLine("    Vector2 scale = Scale;");
        sb.Append(indent).AppendLine("    int frame = _animator?.Frames is not null ? _animator.Frame : Frame;");
        sb.AppendLine();
        sb.Append(indent).AppendLine("    if (_cachedBoundingBoxValid &&");
        sb.Append(indent).AppendLine("        position.X == _cachedBoundingBoxPosition.X &&");
        sb.Append(indent).AppendLine("        position.Y == _cachedBoundingBoxPosition.Y &&");
        sb.Append(indent).AppendLine("        scale.X == _cachedBoundingBoxScale.X &&");
        sb.Append(indent).AppendLine("        scale.Y == _cachedBoundingBoxScale.Y &&");
        sb.Append(indent).AppendLine("        frame == _cachedBoundingBoxFrame)");
        sb.Append(indent).AppendLine("        return _cachedBoundingBox;");
        sb.AppendLine();
        sb.Append(indent).AppendLine("    Texture2D? texture = SpriteFrames?.GetFrameTexture(" +
                                     "_cachedAnimation, frame);");
        sb.Append(indent).AppendLine("    Rect2 result;");
        sb.Append(indent).AppendLine("    if (texture is null)");
        sb.Append(indent).AppendLine("    {");
        sb.Append(indent).AppendLine("        result = SpriteBounds.Empty(position);");
        sb.Append(indent).AppendLine("    }");
        sb.Append(indent).AppendLine("    else");
        sb.Append(indent).AppendLine("    {");
        sb.Append(indent).AppendLine("        Rect2 local = SpriteBounds.LocalRect(" +
                                     "Centered, Offset, _sizeCache.Get(texture));");
        sb.Append(indent).AppendLine("        result = SpriteBounds.ToWorldRect(position, local, scale);");
        sb.Append(indent).AppendLine("    }");
        sb.AppendLine();
        sb.Append(indent).AppendLine("    _cachedBoundingBoxPosition = position;");
        sb.Append(indent).AppendLine("    _cachedBoundingBoxScale = scale;");
        sb.Append(indent).AppendLine("    _cachedBoundingBoxFrame = frame;");
        sb.Append(indent).AppendLine("    _cachedBoundingBox = result;");
        sb.Append(indent).AppendLine("    _cachedBoundingBoxValid = true;");
        sb.Append(indent).AppendLine("    return result;");
        sb.Append(indent).AppendLine("}");
        sb.AppendLine();
    }

    private static void EmitSpriteVisualMembers(StringBuilder sb, string indent, string coreMod)
    {
        sb.Append(indent).AppendLine("private Rect2 _cachedLocalRect;");
        sb.Append(indent).AppendLine("private Texture2D? _cachedTexture;");
        sb.AppendLine();
        sb.Append(indent).AppendLine("public Animator? Animator => null;");
        sb.Append(indent).AppendLine("public Animator? ActiveAnimator => null;");
        sb.AppendLine();
        sb.Append(indent).Append(coreMod).AppendLine(" void ReCreateCore() => _cachedTexture = null;");
        sb.AppendLine();
        sb.Append(indent).Append(coreMod).AppendLine(" bool IsDrawnCore()");
        sb.Append(indent).AppendLine("{");
        sb.Append(indent).AppendLine("    Texture2D? texture = Texture;");
        sb.Append(indent).AppendLine("    return Visible &&");
        sb.Append(indent).AppendLine("           texture is not null &&");
        sb.Append(indent).AppendLine("           GameObjectCore.IsDrawn(" +
                                     "Position, RegionEnabled ? RegionRect.Size : texture.GetSize());");
        sb.Append(indent).AppendLine("}");
        sb.AppendLine();
        sb.Append(indent).Append(coreMod).AppendLine(" Rect2 GetSpriteRectCore()");
        sb.Append(indent).AppendLine("{");
        sb.Append(indent).AppendLine("    if (Texture is null) return SpriteBounds.Empty(Position);");
        sb.Append(indent).AppendLine("    if (Texture == _cachedTexture) return SpriteBounds.ToWorldRect(" +
                                     "Position, _cachedLocalRect, Scale);");
        sb.Append(indent).AppendLine("    _cachedLocalRect = GetRect();");
        sb.Append(indent).AppendLine("    _cachedTexture = Texture;");
        sb.Append(indent).AppendLine("    return SpriteBounds.ToWorldRect(Position, _cachedLocalRect, Scale);");
        sb.Append(indent).AppendLine("}");
        sb.AppendLine();
    }

    private static void EmitNode2DVisualMembers(
        StringBuilder sb, string indent, string coreMod, string animatorSetterMod)
    {
        sb.Append(indent).AppendLine("private TextureSizeCache _sizeCache;");
        sb.Append(indent).AppendLine("private Animator? _animator;");
        sb.AppendLine();
        sb.Append(indent).AppendLine("public Animator? ActiveAnimator => _animator;");
        sb.AppendLine();
        sb.Append(indent).AppendLine("public Animator? Animator");
        sb.Append(indent).AppendLine("{");
        sb.Append(indent).AppendLine("    get => _animator;");
        sb.Append(indent).Append("    ").Append(animatorSetterMod).AppendLine(" set");
        sb.Append(indent).AppendLine("    {");
        sb.Append(indent).AppendLine("        if (ReferenceEquals(_animator, value)) return;");
        sb.Append(indent).AppendLine("        _animator = value;");
        sb.Append(indent).AppendLine("        _core.NotifyAnimatorChanged(this);");
        sb.Append(indent).AppendLine("    }");
        sb.Append(indent).AppendLine("}");
        sb.AppendLine();
        sb.Append(indent).Append(coreMod).AppendLine(" void ReCreateCore()");
        sb.Append(indent).AppendLine("{");
        sb.Append(indent).AppendLine("    _sizeCache = default;");
        sb.Append(indent).AppendLine("    Animator?.ResetFrames();");
        sb.Append(indent).AppendLine("}");
        sb.AppendLine();
        sb.Append(indent).Append(coreMod).AppendLine(" bool IsDrawnCore()");
        sb.Append(indent).AppendLine("{");
        sb.Append(indent).AppendLine("    if (!Visible) return false;");
        sb.Append(indent).AppendLine("    Animator? animator = Animator;");
        sb.Append(indent).AppendLine("    Texture2D? texture = animator?.Frames?.GetFrameTexture(" +
                                     "Animator.DefaultAnimationName, animator.Frame);");
        sb.Append(indent).AppendLine("    return texture is not null && GameObjectCore.IsDrawn(" +
                                     "Position, _sizeCache.Get(texture));");
        sb.Append(indent).AppendLine("}");
        sb.AppendLine();
        sb.Append(indent).Append(coreMod).AppendLine(" Rect2 GetSpriteRectCore()");
        sb.Append(indent).AppendLine("{");
        sb.Append(indent).AppendLine("    AnimatedSprite2D? animated = Animator?.Sprite;");
        sb.Append(indent).AppendLine("    return animated is not null");
        sb.Append(indent).AppendLine("        ? GameObjectCore.GetAnimatedChildRect(" +
                                     "Position, Scale, animated, ref _sizeCache)");
        sb.Append(indent).AppendLine("        : SpriteBounds.Empty(Position);");
        sb.Append(indent).AppendLine("}");
        sb.AppendLine();
    }
}
