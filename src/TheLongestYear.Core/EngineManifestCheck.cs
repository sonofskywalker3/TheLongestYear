namespace TheLongestYear.Core;

/// <summary>Verifies that a regenerated engine bundle set matches the live BundleData
/// EXACTLY (key AND value) for every generated key. Key-existence alone is not enough:
/// the engine's write-key space is deliberately invariant across generations, so a live
/// board holding an older loop's bundles (meta saved ahead of a skipped/crashed world
/// save) still has every key — only the VALUES betray the mismatch. On any difference
/// the caller must fall back to the legacy read-and-classify path, which serves live
/// truth by construction.</summary>
public static class EngineManifestCheck
{
    /// <summary>Index of the display-name field in a Data/Bundles value
    /// (<c>name/reward/ingredients/color/count/unused/displayName</c>). Content Patcher packs
    /// rename bundles through it (SVE: "Night Fishing" -> "Night Fish") and that edit lands on the
    /// live board after the engine's write; nothing in classification reads it.</summary>
    public const int DisplayNameField = 6;

    /// <summary>The value with its picture left out: a board saved before 1.2.78 has none, and
    /// nothing in classification reads it.</summary>
    private static string WithoutPicture(string value)
    {
        string[] fields = value.Split('/');
        if (fields.Length <= BundlePictures.PictureField) return value;
        fields[BundlePictures.PictureField] = "";
        return string.Join("/", fields);
    }

    /// <summary>The fields the mod owns: everything before <see cref="DisplayNameField"/>, less the picture.</summary>
    public static string Essential(string value)
    {
        value = WithoutPicture(value);
        string[] fields = value.Split('/');
        if (fields.Length <= DisplayNameField) return value;
        return string.Join("/", fields, 0, DisplayNameField);
    }

    /// <summary>Like <see cref="Matches"/> but ignores the display-name field on both sides.</summary>
    public static bool MatchesIgnoringDisplayName(
        System.Collections.Generic.IReadOnlyDictionary<string, string> generated,
        System.Collections.Generic.IReadOnlyDictionary<string, string> live)
    {
        foreach (var pair in generated)
        {
            if (!live.TryGetValue(pair.Key, out string? liveValue)) return false;
            if (!string.Equals(Essential(liveValue), Essential(pair.Value), System.StringComparison.Ordinal)) return false;
        }
        return true;
    }

    /// <summary>True when every generated entry exists in <paramref name="live"/> with a
    /// byte-identical value, the picture aside.</summary>
    public static bool Matches(
        System.Collections.Generic.IReadOnlyDictionary<string, string> generated,
        System.Collections.Generic.IReadOnlyDictionary<string, string> live)
    {
        foreach (var pair in generated)
        {
            if (!live.TryGetValue(pair.Key, out string? liveValue)) return false;
            if (!string.Equals(WithoutPicture(liveValue), WithoutPicture(pair.Value), System.StringComparison.Ordinal)) return false;
        }
        return true;
    }

    /// <summary>The first generated key whose live value is missing or different, rendered as
    /// <c>key: generated=... live=...</c> for a log line; null when the matching check holds.
    /// <paramref name="ignoreDisplayName"/> mirrors <see cref="MatchesIgnoringDisplayName"/>.</summary>
    public static string? FirstDifference(
        System.Collections.Generic.IReadOnlyDictionary<string, string> generated,
        System.Collections.Generic.IReadOnlyDictionary<string, string> live,
        bool ignoreDisplayName = false)
    {
        foreach (var pair in generated)
        {
            if (!live.TryGetValue(pair.Key, out string? liveValue))
                return $"{pair.Key}: generated='{pair.Value}' live=(missing)";
            string a = ignoreDisplayName ? Essential(pair.Value) : WithoutPicture(pair.Value);
            string b = ignoreDisplayName ? Essential(liveValue) : WithoutPicture(liveValue);
            if (!string.Equals(a, b, System.StringComparison.Ordinal))
                return $"{pair.Key}: generated='{pair.Value}' live='{liveValue}'";
        }
        return null;
    }
}
