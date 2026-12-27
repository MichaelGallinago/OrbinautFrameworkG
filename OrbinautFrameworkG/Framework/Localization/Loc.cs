using Godot;

namespace Framework.Localization;

/// <summary>
///     Provides cached, strongly typed access to localised strings backed by <see cref="TranslationServer" />.
///     Switch locales via <see cref="SetLocale" />, or call <see cref="InvalidateCache" /> if
///     <see cref="TranslationServer" /> is modified directly.
/// </summary>
public static partial class Loc
{
    private static readonly string?[] Cache = new string?[KeyCount];
    private static string _locale = string.Empty;

    /// <summary>
    ///     Gets the active cached locale identifier, querying <see cref="TranslationServer" /> if not yet initialised.
    /// </summary>
    /// <returns>The current locale identifier.</returns>
    public static string GetLocale()
    {
        if (_locale.Length == 0)
            _locale = TranslationServer.GetLocale();

        return _locale;
    }

    /// <summary>
    ///     Sets the active locale on <see cref="TranslationServer" />,
    ///     updates the cached locale, and clears the string cache.
    /// </summary>
    /// <param name="locale">The locale identifier to standardise and activate.</param>
    public static void SetLocale(string locale)
    {
        string standardized = TranslationServer.StandardizeLocale(locale);
        if (standardized.Length == 0) return;

        TranslationServer.SetLocale(standardized);
        Array.Clear(Cache);
        _locale = standardized;
    }

    /// <summary>
    ///     Loads all generated translation resources into <see cref="TranslationServer" />
    ///     and invalidates the string cache if any were added.
    /// </summary>
    public static void LoadTranslations()
    {
        if (TranslationPaths.Length == 0) return;

        var addedAny = false;
        foreach (string path in TranslationPaths)
        {
            if (string.IsNullOrEmpty(path)) continue;

            if (!ResourceLoader.Exists(path))
            {
                GD.PushWarning($"Translation resource not found at '{path}'.");
                continue;
            }

            Translation? translation = GD.Load<Translation>(path);
            if (translation is not null)
            {
                TranslationServer.AddTranslation(translation);
                addedAny = true;
            }
            else
            {
                GD.PushError($"Failed to load Translation at '{path}'.");
            }
        }

        if (addedAny)
            InvalidateCache();
    }

    /// <summary>
    ///     Clears the cached strings and resets the cached locale
    ///     so it is re-read from <see cref="TranslationServer" />.
    /// </summary>
    public static void InvalidateCache()
    {
        Array.Clear(Cache);
        _locale = string.Empty;
    }

    private static string Get(int index)
    {
        string? cached = Cache[index];
        if (cached is not null) return cached;

        string resolved = Resolve(index);
        Cache[index] = resolved;
        return resolved;
    }

    private static string Resolve(int index)
    {
        string key = Keys[index];
        string translated = TranslationServer.Translate(key);
        return translated != key ? translated : FallbackValues[index];
    }
}
