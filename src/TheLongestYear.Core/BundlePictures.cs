using System;
using System.Collections.Generic;
using System.Globalization;

namespace TheLongestYear.Core;

/// <summary>The picture on a bundle's own page. The game reads it from the picture field, and with
/// that field empty it uses the bundle's index as a place on LooseSprites\JunimoNote. That is right
/// only for a standard bundle at its own index: an extra bundle (index 9000 up,
/// <see cref="ReservedBundleIndices"/>) pointed far below the sheet and drew nothing, and a remixed
/// or authored bundle showed the standard bundle's picture (Nexus, 2026-12-23).</summary>
public static class BundlePictures
{
    /// <summary>Index of the picture field in a Data/Bundles value.</summary>
    public const int PictureField = 5;

    /// <summary>The game's priciest Vault picture, which the extra Vault bundles are modelled on.</summary>
    public const string VaultExtraPicture = "26";

    /// <summary>A standard picture of each room, for a saved extra bundle nothing names any more (another
    /// mod's bundle with no picture, or from a mod since removed). Extras have none of their own.</summary>
    private static readonly IReadOnlyDictionary<string, string> RoomPictures = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["Pantry"] = "0", ["Fish Tank"] = "6", ["Crafts Room"] = "13", ["Boiler Room"] = "20",
        ["Vault"] = VaultExtraPicture, ["Bulletin Board"] = "31",
    };

    /// <summary>The picture a spec shows: its own, or the one its index stands for.</summary>
    public static string PictureOf(BundleSpec spec)
        => string.IsNullOrWhiteSpace(spec.Picture) ? spec.Index.ToString(CultureInfo.InvariantCulture) : spec.Picture;

    /// <summary>The spec at another index, still showing the picture it had.</summary>
    public static BundleSpec MoveTo(BundleSpec spec, int index)
        => spec with { Index = index, Picture = PictureOf(spec) };

    /// <summary>'/' separates the fields; the game's texture names take a backslash as well.</summary>
    public static string Clean(string? picture) => picture?.Replace('/', '\\') ?? "";

    /// <summary>A saved entry with its missing picture filled in from <paramref name="byName"/>, or
    /// null when it has one, needs none (its index already is the picture) or is not known.</summary>
    public static string? Fill(string key, string value, IReadOnlyDictionary<string, string> byName)
    {
        string[] fields = value.Split('/');
        if (fields.Length <= PictureField || !string.IsNullOrWhiteSpace(fields[PictureField]))
            return null;
        ParsedBundle bundle = BundleParsing.Parse(key, value);
        string? picture = byName.TryGetValue(bundle.Name, out string? named) ? named
            : ReservedBundleIndices.IsReserved(bundle.Index) ? RoomPictures.GetValueOrDefault(bundle.Room)
            : null;
        if (string.IsNullOrWhiteSpace(picture) || picture == bundle.Index.ToString(CultureInfo.InvariantCulture))
            return null;
        fields[PictureField] = Clean(picture);
        return string.Join("/", fields);
    }
}
