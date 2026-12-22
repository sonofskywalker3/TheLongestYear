using System;

namespace TheLongestYear.Core.YearTwo;

/// <summary>How a farm gets into Year 2.</summary>
public enum YearTwoStart
{
    /// <summary>It never won, or its winning year could not be copied: the next win makes the copy.</summary>
    NotYet,
    /// <summary>It looped on after its win: Year 2 begins from the clear save, as a second farm.</summary>
    FromClearSave,
    /// <summary>It kept playing and waits at the Year 2 notice: Year 2 begins here, this morning.</summary>
    ThisMorning,
    /// <summary>It kept playing past that morning on an older version: Year 2 begins on its next Spring 1.</summary>
    NextSpring1,
}

/// <summary>Which farm Year 2 is played on, and how the second farm is named on disk.</summary>
public static class YearTwoFarm
{
    private const int DaysPerSeason = 28;
    private const string IdOpen = "<uniqueIDForThisGame>";
    private const string IdClose = "</uniqueIDForThisGame>";

    /// <summary>This farm was made from a clear save. It must not make a clear save of its own: the copy
    /// was taken before the first farm could write down that it has one.</summary>
    public static void Mark(MetaState meta, string clearSaveName)
    {
        meta.YearTwoOrigin = clearSaveName;
        meta.ClearSaveName = clearSaveName;
    }

    public static bool Is(MetaState meta) => !string.IsNullOrEmpty(meta.YearTwoOrigin);

    /// <param name="year">The game's own year, 1 on a farm that has not reached its second spring.</param>
    public static YearTwoStart StartFor(MetaState meta, int year, Season season, int dayOfMonth)
    {
        if (dayOfMonth < 1 || dayOfMonth > DaysPerSeason) throw new ArgumentOutOfRangeException(nameof(dayOfMonth));
        if (string.IsNullOrEmpty(meta.ClearSaveName)) return YearTwoStart.NotYet;
        // Looping on clears VictoryAcknowledged, so a farm that has it is still its won run.
        if (!meta.VictoryAcknowledged || meta.LoopedAfterWin) return YearTwoStart.FromClearSave;
        if (year < 2) return YearTwoStart.FromClearSave;
        return season == Season.Spring && dayOfMonth == 1 ? YearTwoStart.ThisMorning : YearTwoStart.NextSpring1;
    }

    /// <summary>Spring 1 of year 2 on a farm that is going on into Year 2, not yet begun.</summary>
    public static bool BeginsThisMorning(MetaState meta, int year, Season season, int dayOfMonth)
        => !meta.Year2Started && year >= 2 && season == Season.Spring && dayOfMonth == 1
           && (Is(meta) || StartFor(meta, year, season, dayOfMonth) == YearTwoStart.ThisMorning);

    /// <summary>Year 2 begins: the JP of year 1 is gone, spent or not, and the notice that Year 2 is
    /// coming has nothing left to say.</summary>
    public static void Begin(MetaState meta)
    {
        meta.Year2Started = true;
        meta.JunimoPoints = 0;
        meta.Year2WallArmed = false;
    }

    /// <summary>The save folder (and main file) of the second farm: the same farm name with its own id,
    /// which is how the game tells two farms of one name apart.</summary>
    public static string FolderName(string clearSaveName, ulong newId)
    {
        int split = clearSaveName.LastIndexOf('_');
        if (split <= 0 || !ulong.TryParse(clearSaveName[(split + 1)..], out ulong oldId))
            throw new FormatException($"'{clearSaveName}' is not a save folder name.");
        if (oldId == newId) throw new ArgumentException("The second farm needs an id of its own.", nameof(newId));
        return $"{clearSaveName[..split]}_{newId}";
    }

    /// <summary>The main save file with the new id in it. The game builds the folder name from this id
    /// when it saves, so a copy that kept the old one would write over the first farm.</summary>
    public static string WithId(string saveXml, ulong newId)
    {
        int open = saveXml.IndexOf(IdOpen, StringComparison.Ordinal);
        int close = open < 0 ? -1 : saveXml.IndexOf(IdClose, open, StringComparison.Ordinal);
        if (close < 0 || saveXml.IndexOf(IdOpen, close, StringComparison.Ordinal) >= 0)
            throw new FormatException("The save file does not hold exactly one game id.");
        return string.Concat(saveXml.AsSpan(0, open + IdOpen.Length), newId.ToString(), saveXml.AsSpan(close));
    }
}
