using TheLongestYear.Core;
using Xunit;

namespace TheLongestYear.Tests;

public class SkillModProgressTests
{
    [Theory]
    [InlineData("Xsyy.SimpleSkillsExtented2/progress", true)]
    [InlineData("Xsyy.SimpleSkillsExtended/healthBonus", true)]
    [InlineData("Xsyy.SimpleSkillsExtended/effect/anything", true)]
    [InlineData("Xsyy.SimpleMasteryExpansion/achievements.v1", true)]
    [InlineData("ApexMastery.Unlocked", true)]
    [InlineData("ApexMastery.AscensionCount", true)]
    [InlineData("Apex.UsedRevive", true)]
    [InlineData("Kedi.VPP.TalentPointCount", true)]
    [InlineData("Kedi.VPP.DisabledTalents", true)]
    // Another mod's data, a near miss on each prefix, and nothing at all stay.
    [InlineData("Xsyy.SimpleCooking/progress", false)]
    [InlineData("Apex.Other", false)]
    [InlineData("ApexMasteryX", false)]
    [InlineData("KediDili.VanillaPlusProfessions/LastInput", false)]
    [InlineData("sonofskywalker3.TheLongestYear/anything", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void IsRewoundModDataKey_matches_only_the_listed_mods(string key, bool expected)
        => Assert.Equal(expected, SkillModProgress.IsRewoundModDataKey(key));

    [Fact]
    public void VppTalentPointsFor_is_one_point_per_kept_level()
    {
        Assert.Equal(0, SkillModProgress.VppTalentPointsFor(new[] { 0, 0, 0, 0, 0 }));
        Assert.Equal(15, SkillModProgress.VppTalentPointsFor(new[] { 10, 5, 0, 0, 0 }));
        Assert.Equal(0, SkillModProgress.VppTalentPointsFor(null));
    }
}
