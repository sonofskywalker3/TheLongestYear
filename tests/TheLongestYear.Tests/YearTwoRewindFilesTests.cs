using System;
using System.IO;
using TheLongestYear.Core.YearTwo;
using Xunit;

namespace TheLongestYear.Tests;

/// <summary>Each test leaves the disk as a kill at one moment would, then starts the game again.</summary>
public sealed class YearTwoRewindFilesTests : IDisposable
{
    private const string Name = "Oak_123";
    private const string Id = "rewind-7";
    private readonly string _temp = Path.Combine(Path.GetTempPath(), "tly-year2-" + Guid.NewGuid().ToString("N"));
    private readonly YearTwoRewindFiles _files;

    public YearTwoRewindFilesTests()
    {
        _files = new YearTwoRewindFiles(Saves, Root, Name);
        WriteFarm(Farm, "first morning");
        _files.KeepStart();
        WriteFarm(Farm, "Fall 28");
    }

    public void Dispose() => Directory.Delete(_temp, recursive: true);

    private string Saves => Path.Combine(_temp, "Saves");
    private string Root => Path.Combine(_temp, "YearTwo");
    private string Farm => Path.Combine(Saves, Name);
    private string Kept(string folder) => Path.Combine(Root, Name, folder);

    private static void WriteFarm(string folder, string day)
    {
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, Name), $"<SaveGame>{day}</SaveGame>");
        File.WriteAllText(Path.Combine(folder, "SaveGameInfo"), $"<Farmer>{day}</Farmer>");
    }

    private void AssertFirstMorningOnly()
    {
        Assert.Contains("first morning", File.ReadAllText(Path.Combine(Farm, Name)));
        Assert.Contains("first morning", File.ReadAllText(Path.Combine(Farm, "SaveGameInfo")));
        Assert.Equal(new[] { Farm }, Directory.GetDirectories(Saves));
    }

    [Fact]
    public void Nothing_happens_to_a_farm_with_no_rewind_under_way()
    {
        Assert.Equal(YearTwoRebuild.None, _files.Rebuild(Id));
        Assert.Contains("Fall 28", File.ReadAllText(Path.Combine(Farm, Name)));
    }

    [Fact]
    public void A_committed_rewind_brings_the_first_morning_back_and_finishing_leaves_only_the_start_copy()
    {
        _files.Commit("{}");
        Assert.Equal(YearTwoRebuild.Rebuilt, _files.Rebuild(Id));
        AssertFirstMorningOnly();
        _files.Finish();
        Assert.False(_files.Pending);
        Assert.Equal(new[] { Kept("start") }, Directory.GetFileSystemEntries(Path.Combine(Root, Name)));
    }

    [Theory]
    [InlineData("half a stage")]
    [InlineData("old farm set aside, nothing in Saves")]
    [InlineData("rebuilt, not loaded")]
    [InlineData("arrival half saved")]
    public void Killed_anywhere_before_the_arrival_is_saved_it_is_built_again(string when)
    {
        _files.Commit("{}");
        switch (when)
        {
            case "half a stage":
                Directory.CreateDirectory(Kept("stage"));
                File.WriteAllText(Path.Combine(Kept("stage"), Name), "<SaveGame>first");
                break;
            case "old farm set aside, nothing in Saves":
                Directory.Move(Farm, Kept("old"));
                break;
            case "rebuilt, not loaded":
                _files.Rebuild(Id);
                break;
            case "arrival half saved":
                _files.Rebuild(Id);
                File.Delete(Path.Combine(Farm, "SaveGameInfo"));
                File.WriteAllText(Path.Combine(Farm, Name), $"<SaveGame>{Id}");
                break;
        }

        Assert.Equal(YearTwoRebuild.Rebuilt, _files.Rebuild(Id));
        AssertFirstMorningOnly();
        Assert.Contains("Fall 28", File.ReadAllText(Path.Combine(Kept("old"), Name)));
    }

    [Fact]
    public void Killed_after_the_arrival_is_saved_it_is_not_built_again()
    {
        _files.Commit("{}");
        _files.Rebuild(Id);
        WriteFarm(Farm, "arrived " + Id);
        Assert.Equal(YearTwoRebuild.AlreadyArrived, _files.Rebuild(Id));
        Assert.Contains("arrived", File.ReadAllText(Path.Combine(Farm, Name)));
        Assert.False(_files.Pending);
        Assert.False(Directory.Exists(Kept("old")));
    }

    [Fact]
    public void What_an_earlier_rewind_left_behind_is_not_taken_for_the_farm_being_left()
    {
        WriteFarm(Kept("old"), "an older loop");
        _files.Commit("{}");
        _files.Rebuild(Id);
        Assert.Contains("Fall 28", File.ReadAllText(Path.Combine(Kept("old"), Name)));
    }

    [Fact]
    public void A_damaged_start_copy_leaves_the_farm_in_saves_alone()
    {
        _files.Commit("{}");
        File.WriteAllText(Path.Combine(Kept("start"), Name), "<SaveGame>fir");
        Assert.Throws<IOException>(() => _files.Rebuild(Id));
        Assert.Contains("Fall 28", File.ReadAllText(Path.Combine(Farm, Name)));
        Assert.True(_files.Pending);
    }

    [Fact]
    public void The_start_copy_is_never_replaced_and_a_half_written_save_is_never_taken()
    {
        _files.KeepStart();
        Assert.Contains("first morning", File.ReadAllText(Path.Combine(Kept("start"), Name)));

        var other = new YearTwoRewindFiles(Saves, Root, "Elm_9");
        Directory.CreateDirectory(Path.Combine(Saves, "Elm_9"));
        File.WriteAllText(Path.Combine(Saves, "Elm_9", "Elm_9"), "<SaveGame>half");
        Assert.Throws<IOException>(other.KeepStart);
        Assert.Throws<IOException>(() => other.Commit("{}"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("..")]
    [InlineData("a/b")]
    public void A_name_that_is_not_one_folder_is_refused(string name)
        => Assert.Throws<ArgumentException>(() => new YearTwoRewindFiles(Saves, Root, name));
}
