using TheLongestYear.Core;
using Xunit;

namespace TheLongestYear.Tests;

/// <summary>Which scenes the rewind must let play again because they needed a relationship.</summary>
public class RelationshipConditionsTests
{
    [Theory]
    [InlineData("58614014/f Edward 1000 Tristan 250/w sunny", true)]
    [InlineData("91005264/D Edward", true)]
    [InlineData("91105264/O Edward", true)]
    [InlineData("1/t 600 900/R", true)]
    [InlineData("2/Dating Sam", true)]
    [InlineData("3/spouse Sam", true)]
    [InlineData("4/Friendship Sam 500", true)]
    [InlineData("5/o Edward/e 90905264", false)]     // not married
    [InlineData("6/!Dating Sam", false)]
    [InlineData("7/Rf", false)]                      // no roommate
    [InlineData("9/!o Edward", true)]                // not "not married"
    [InlineData("10/!Rf", true)]
    [InlineData("11/!NotSpouse Sam", true)]
    [InlineData("12/G PLAYER_HEARTS Any Naveen 3/G SYNCED_RANDOM day x 0.2", true)]
    [InlineData("13/G IS_PASSIVE_FESTIVAL_TODAY X, PLAYER_NPC_RELATIONSHIP Current Isis Divorced", true)]
    [InlineData("14/G !PLAYER_NPC_RELATIONSHIP Current Any Dating", false)]
    [InlineData("15/!G PLAYER_HEARTS Current Sam 3", false)]
    [InlineData("8/d Mon Tue/r 0.5", false)]         // weekday and random chance, not D and R
    [InlineData("D Edward", false)]                  // the id itself is not a condition
    [InlineData("", false)]
    [InlineData(null, false)]
    public void NeedsRelationship_ReadsEveryPositiveSpelling(string? key, bool expected)
        => Assert.Equal(expected, RelationshipConditions.NeedsRelationship(key));
}
