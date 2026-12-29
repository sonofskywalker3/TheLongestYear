using System.Collections.Generic;
using System.Linq;
using TheLongestYear.Core;
using Xunit;

namespace TheLongestYear.Tests;

/// <summary>Filling in the pictures of a board saved without them (Nexus, 2026-12-23).</summary>
public class BundlePicturesTests
{
    private static readonly Dictionary<string, string> ByName = new()
    {
        ["Spring Foraging"] = "13",
        ["Sticky"] = "LooseSprites\\BundleSprites:10",
        ["Night Fishing"] = "9",
    };

    [Theory]
    [InlineData("Crafts Room/9010", "Spring Foraging/O 495 30/(O)16 61 0/0/4//Spring Foraging", "Spring Foraging/O 495 30/(O)16 61 0/0/4/13/Spring Foraging")]
    [InlineData("Crafts Room/17", "Sticky/O 1 1/(O)92 500 0/3/1//Sticky", "Sticky/O 1 1/(O)92 500 0/3/1/LooseSprites\\BundleSprites:10/Sticky")]
    [InlineData("Vault/9019", "62,500g/BO 21 1/-1 62500 62500/5/1//62,500g", "62,500g/BO 21 1/-1 62500 62500/5/1/26/62,500g")]
    [InlineData("Fish Tank/9001", "Night Fishing/O 1 1/(O)140 1 0/1/1//Night Fish", "Night Fishing/O 1 1/(O)140 1 0/1/1/9/Night Fish")]   // renamed by a pack
    [InlineData("Pantry/9001", "Somebody Else's/O 1 1/(O)24 1 0/0/1//Somebody Else's", "Somebody Else's/O 1 1/(O)24 1 0/0/1/0/Somebody Else's")]   // unknown: its room's
    public void A_missing_picture_is_filled(string key, string value, string expected)
        => Assert.Equal(expected, BundlePictures.Fill(key, value, ByName));

    [Theory]
    [InlineData("Crafts Room/13", "Spring Foraging/O 495 30/(O)16 1 0/0/4//Spring Foraging")]     // its index is its picture
    [InlineData("Crafts Room/17", "Sticky/O 1 1/(O)92 500 0/3/1/Mods\\Own:2/Sticky")]              // has one
    [InlineData("Vault/24", "6,250g/O 1 1/-1 6250 6250/2/1//6,250g")]                             // a normal Vault bag
    [InlineData("Pantry/4", "Somebody Else's/O 1 1/(O)24 1 0/0/1//Somebody Else's")]              // unknown, but its index has a picture
    [InlineData("Pantry/0", "Short/O 1 1/(O)24 1 0")]
    public void Anything_else_is_left_alone(string key, string value)
        => Assert.Null(BundlePictures.Fill(key, value, ByName));

    [Fact]
    public void Every_authored_bundle_has_a_picture()
        => Assert.DoesNotContain(AuthoredBundleCatalog.All, def => string.IsNullOrWhiteSpace(def.Picture));
}
