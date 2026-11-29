using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using TheLongestYear.Core;
using Xunit;

namespace TheLongestYear.Tests;

public class CustomSkillResetTests
{
    [Fact]
    public void SkillsToReset_NullApi_IsEmpty()
        => Assert.Empty(CustomSkillReset.SkillsToReset(null));

    [Fact]
    public void SkillsToReset_KeepsEverySkillOnceInOrder_DropsBlanks()
    {
        var skills = CustomSkillReset.SkillsToReset(new[] { "moonslime.Luck", "", "spacechase0.Cooking", "moonslime.Luck", " ", "moonslime.Archaeology" });
        Assert.Equal(new[] { "moonslime.Luck", "spacechase0.Cooking", "moonslime.Archaeology" }, skills);
    }

    [Theory]
    [InlineData("skills", "smapi/mod-data/spacechase0.spacecore/skills")]
    [InlineData("dungeons", "smapi/mod-data/spacechase0.spacecore/spacechase0.spacecore_deepestdungeonlevels")]
    public void DataKeys_MatchSmapisSaveDataKeysForSpaceCore(string which, string expected)
        => Assert.Equal(expected, which == "skills" ? CustomSkillReset.SpaceCoreSkillsDataKey : CustomSkillReset.SpaceCoreDungeonDepthDataKey);

    private static readonly IReadOnlyDictionary<string, int> NoKeeps = new Dictionary<string, int>();

    [Theory]
    [InlineData(15000, 0, -15000)]
    [InlineData(0, 0, 0)]
    [InlineData(0, 3300, 3300)]
    [InlineData(9000, 3300, -5700)]
    public void AmountTo_IsTheDifferenceToTheTarget(int xp, int target, int expected)
        => Assert.Equal(expected, CustomSkillReset.AmountTo(xp, target));

    [Fact]
    public void SetPlayer_NoKeeps_ZeroesOnlyThatPlayer_KeepsFarmhands()
    {
        const string json = "{\"111\":{\"moonslime.Luck\":15000,\"spacechase0.Cooking\":380,\"gone.Skill\":5},\"222\":{\"moonslime.Luck\":770}}";

        var outcome = CustomSkillReset.SetPlayerInSavedTable(json, 111, NoKeeps, out string? result, out var changed);

        Assert.Equal(CustomSkillReset.SavedTableOutcome.Changed, outcome);
        var table = JsonNode.Parse(result!)!.AsObject();
        Assert.Equal(0, (int)table["111"]!["moonslime.Luck"]!);
        Assert.Equal(0, (int)table["111"]!["spacechase0.Cooking"]!);
        // Skills from a mod that is no longer installed reset too ("all of them").
        Assert.Equal(0, (int)table["111"]!["gone.Skill"]!);
        // The rewind resets only the host; a farmhand's row stays.
        Assert.Equal(770, (int)table["222"]!["moonslime.Luck"]!);
        Assert.Equal(new[] { "moonslime.Luck", "spacechase0.Cooking", "gone.Skill" }, changed);
    }

    [Fact]
    public void SetPlayer_KeptSkill_GetsItsXp_AddedWhenMissing_InItsRegisteredCasing()
    {
        // Saved under other casing (SpaceCore's live table is case-sensitive, its registry is not),
        // and one kept skill with no saved entry at all (a reinstalled mod).
        const string json = "{\"111\":{\"spacechase0.luckskill\":15000,\"other.Skill\":40}}";
        var keeps = new Dictionary<string, int> { ["spacechase0.LuckSkill"] = 3300, ["moonslime.Cooking"] = 380 };

        var outcome = CustomSkillReset.SetPlayerInSavedTable(json, 111, keeps, out string? result, out _);

        Assert.Equal(CustomSkillReset.SavedTableOutcome.Changed, outcome);
        var row = JsonNode.Parse(result!)!["111"]!;
        Assert.Equal(3300, (int)row["spacechase0.LuckSkill"]!);
        Assert.Equal(3300, (int)row["spacechase0.luckskill"]!);
        Assert.Equal(380, (int)row["moonslime.Cooking"]!);
        Assert.Equal(0, (int)row["other.Skill"]!);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("{}")]
    [InlineData("{\"222\":{\"a\":7}}")]
    public void SetPlayer_KeptSkillWithNoTableOrRow_WritesTheRow(string? json)
    {
        var keeps = new Dictionary<string, int> { ["a"] = 100 };

        var outcome = CustomSkillReset.SetPlayerInSavedTable(json, 111, keeps, out string? result, out _);

        Assert.Equal(CustomSkillReset.SavedTableOutcome.Changed, outcome);
        Assert.Equal(100, (int)JsonNode.Parse(result!)!["111"]!["a"]!);
    }

    [Theory]
    [InlineData("{\"111\":{\"a\":0}}", false)]
    [InlineData("{\"111\":{\"a\":100}}", true)]
    [InlineData(null, false)]
    [InlineData("{\"222\":{\"a\":7}}", false)]
    public void SetPlayer_AlreadyAtTarget_NothingToChange(string? json, bool keepA)
    {
        var keeps = keepA ? new Dictionary<string, int> { ["a"] = 100 } : NoKeeps;
        var outcome = CustomSkillReset.SetPlayerInSavedTable(json, 111, keeps, out string? result, out var changed);
        Assert.Equal(CustomSkillReset.SavedTableOutcome.NothingToChange, outcome);
        Assert.Null(result);
        Assert.Empty(changed);
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("{\"111\":")]
    [InlineData("[1,2]")]
    [InlineData("42")]
    [InlineData("{\"111\":5}")]
    [InlineData("{\"111\":[1]}")]
    public void SetPlayer_MalformedOrWrongShape_IsUnexpected(string json)
    {
        Assert.Equal(CustomSkillReset.SavedTableOutcome.Unexpected,
            CustomSkillReset.SetPlayerInSavedTable(json, 111, NoKeeps, out string? result, out _));
        Assert.Null(result);
    }

    [Fact]
    public void SetPlayer_NegativePlayerId_RoundTrips()
    {
        var outcome = CustomSkillReset.SetPlayerInSavedTable("{\"-42\":{\"a\":10}}", -42, NoKeeps, out string? result, out var changed);
        Assert.Equal(CustomSkillReset.SavedTableOutcome.Changed, outcome);
        Assert.Equal("{\"-42\":{\"a\":0}}", result);
        Assert.Single(changed);
    }

    // Custom skill keeps (CustomSkillKeeps): rows, ids, rewind targets, pickers, recipes.

    private static readonly int[] TenLevels = { 100, 380, 770, 1300, 2150, 3300, 4800, 6900, 10000, 15000 };

    private static CustomSkillEntry Entry(string id = "spacechase0.LuckSkill", int[]? curve = null, int[]? picks = null)
        => CustomSkillKeeps.Assign(new[] { new CustomSkillInfo(id, "Luck", curve ?? TenLevels, picks ?? new[] { 5, 10 }) }).Single();

    [Theory]
    [InlineData("spacechase0.LuckSkill", "spacechase0_luckskill")]
    [InlineData("moonslime.Cooking", "moonslime_cooking")]
    [InlineData("a_b", "a-5f-b")]
    [InlineData("a b:c", "a-20-b-3a-c")]
    public void Slug_IsFromTheIdAlone_AndOnlyUsesIdSafeCharacters(string id, string slug)
        => Assert.Equal(slug, CustomSkillKeeps.Slug(id));

    [Fact]
    public void Slug_DifferentIdsNeverShareOne_SameIdInOtherCasingDoes()
    {
        Assert.NotEqual(CustomSkillKeeps.Slug("a.b"), CustomSkillKeeps.Slug("a_b"));
        Assert.Equal(CustomSkillKeeps.Slug("A.B"), CustomSkillKeeps.Slug("a.b"));
        var entries = CustomSkillKeeps.Assign(new[]
        {
            new CustomSkillInfo("x.Skill", "X", TenLevels, new int[0]),
            new CustomSkillInfo("X.SKILL", "X again", TenLevels, new int[0]),
            new CustomSkillInfo(" ", "blank", TenLevels, new int[0]),
            new CustomSkillInfo("no.Levels", "none", new int[0], new int[0]),
        });
        Assert.Equal(new[] { "x_skill" }, entries.Select(e => e.Slug));
    }

    [Fact]
    public void Rows_MirrorTheVanillaSkillChain()
    {
        var rows = CustomSkillKeeps.Rows(new[] { Entry() }).ToList();

        Assert.Equal(10, rows.Count);
        Assert.Equal("keep_modskill_spacechase0_luckskill_level_1", rows[0].Id);
        Assert.Null(rows[0].PrerequisiteId);
        Assert.Equal(rows[3].Id, rows[4].PrerequisiteId);
        Assert.Equal("modskill:spacechase0_luckskill:5", rows[4].RunReachRequirement);
        Assert.All(rows, r => Assert.Equal(UpgradeCategory.Carryover, r.Category));
        var vanilla = UpgradeCatalog.All.Where(u => u.Id.StartsWith("keep_farming_level_")).Select(u => u.Cost);
        Assert.Equal(vanilla, rows.Select(r => r.Cost));
    }

    [Fact]
    public void Rows_ProfessionWordingFollowsTheSkillsOwnPickLevels_AndStopAtTen()
    {
        var curve = Enumerable.Range(1, 12).Select(i => i * 100).ToArray();
        var rows = CustomSkillKeeps.Rows(new[] { Entry(curve: curve, picks: new[] { 3, 12 }) }).ToList();
        var shortSkill = CustomSkillKeeps.Rows(new[] { Entry(curve: new[] { 10, 20, 30, 40, 50 }, picks: new int[0]) }).ToList();

        Assert.Equal(10, rows.Count);
        I18nFixture.InstallGlobalProvider();
        Assert.Equal(new[] { 3 }, rows.Select((r, i) => (r, i))
            .Where(p => p.r.Description.Contains("profession picker")).Select(p => p.i + 1));
        Assert.Equal(5, shortSkill.Count);
    }

    [Fact]
    public void KeptXp_IsTheKeptLevelsCurveValue_OnlyForKeptSkills()
    {
        CustomSkillEntry luck = Entry();
        CustomSkillEntry cooking = Entry("moonslime.Cooking");
        var meta = new MetaState { OwnedUpgrades = { luck.Slug == "" ? "" : CustomSkillKeeps.KeepId(luck.Slug, 1),
            CustomSkillKeeps.KeepId(luck.Slug, 2), CustomSkillKeeps.KeepId(luck.Slug, 3), "keep_farming_level_9" } };

        var xp = CustomSkillKeeps.KeptXp(meta, new[] { luck, cooking });

        Assert.Equal(new Dictionary<string, int> { ["spacechase0.LuckSkill"] = 770 }, xp);
        Assert.Equal(new[] { 5 }, CustomSkillKeeps.PickerLevels(luck, 7));
        Assert.Equal(new[] { 5, 10 }, CustomSkillKeeps.PickerLevels(luck, 10));
        Assert.Empty(CustomSkillKeeps.PickerLevels(luck, 4));
    }

    [Theory]
    [InlineData("a/b/c/moonslime.Cooking 3", 3, true)]
    [InlineData("a/b/c/s moonslime.cooking 3", 3, true)]
    [InlineData("a/b/c/moonslime.Cooking 4", 3, false)]
    [InlineData("a/b/c/Farming 1", 3, false)]
    [InlineData("a/b/c/default", 3, false)]
    [InlineData("a/b/c", 3, false)]
    public void MeetsRecipeUnlock_ReadsTheCustomSkillGate(string data, int field, bool met)
        => Assert.Equal(met, CustomSkillKeeps.MeetsRecipeUnlock(data, field, new Dictionary<string, int> { ["moonslime.Cooking"] = 3 }));
}
