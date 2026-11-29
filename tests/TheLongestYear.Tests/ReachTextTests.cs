using TheLongestYear.Core;
using Xunit;

namespace TheLongestYear.Tests;

public class ReachTextTests
{
    public ReachTextTests() => I18nFixture.InstallGlobalProvider();

    [Theory]
    [InlineData("skill:farming:3", "unlocked at Farming 3")]
    [InlineData("building:Stable", "unlocked once it's built")]
    [InlineData("mine:40", "unlocked at floor 40")]
    [InlineData("tool:watering_can:2", "unlocked with a Steel Watering Can")]
    [InlineData("bus", "unlocked once every Vault bundle is paid")]
    public void Describe_names_the_requirement_in_words(string requirement, string contains)
        => Assert.Contains(contains, ReachText.Describe(requirement));

    [Fact]
    public void Another_mods_skill_is_named_by_its_own_display_name()
    {
        CustomSkillKeeps.SetCurrent(CustomSkillKeeps.Assign(new[] { new CustomSkillInfo("spacechase0.LuckSkill", "Luck", new[] { 100 }, new int[0]) }));
        try
        {
            Assert.Contains("unlocked at Luck 4", ReachText.Describe("modskill:spacechase0_luckskill:4"));
        }
        finally
        {
            CustomSkillKeeps.SetCurrent(System.Array.Empty<CustomSkillEntry>());
        }
    }

    [Fact]
    public void Empty_requirement_is_empty_text() => Assert.Equal("", ReachText.Describe(null));
}
