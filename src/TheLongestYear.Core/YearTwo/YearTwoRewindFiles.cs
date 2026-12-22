using System;
using System.IO;

namespace TheLongestYear.Core.YearTwo;

/// <summary>What <see cref="YearTwoRewindFiles.Rebuild"/> found and did.</summary>
public enum YearTwoRebuild
{
    /// <summary>No rewind is under way.</summary>
    None,
    /// <summary>The farm in Saves is now the first morning of Year 2, waiting to be loaded.</summary>
    Rebuilt,
    /// <summary>The rewound farm had already been saved; only the leftovers were cleared.</summary>
    AlreadyArrived,
}

/// <summary>
/// A Year 2 rewind on disk. The farm goes back to a copy of its first morning, under the same name and id.
///
/// The rule that makes it safe to stop at any moment: while the rewind file exists, the save folder is
/// rebuilt from the start copy. The player cannot play until that file is gone, so building it twice gives
/// the same farm. Everything but the farm itself is kept outside Saves, so the game never lists two.
/// </summary>
public sealed class YearTwoRewindFiles
{
    private const string StartFolder = "start";
    private const string StageFolder = "stage";
    private const string OldFolder = "old";
    private const string PartialSuffix = ".partial";
    private const string RewindFile = "rewind.json";
    private const string InfoFile = "SaveGameInfo";
    private const string SaveEnd = "</SaveGame>";
    private const string InfoEnd = "</Farmer>";
    /// <summary>The closing tag is the last thing in the file; this much is read to find it.</summary>
    private const int TailBytes = 256;

    private readonly string _saves;
    private readonly string _root;
    private readonly string _name;

    /// <param name="root">The folder that holds one folder per Year 2 farm.</param>
    /// <param name="name">The farm's save folder name, which is also its main file's name.</param>
    public YearTwoRewindFiles(string savesPath, string root, string name)
    {
        if (string.IsNullOrWhiteSpace(name) || name != Path.GetFileName(name) || name is "." or "..")
            throw new ArgumentException($"'{name}' is not a save folder name.", nameof(name));
        _saves = savesPath;
        _root = Path.Combine(root, name);
        _name = name;
    }

    private string Farm => Path.Combine(_saves, _name);
    private string Start => Path.Combine(_root, StartFolder);
    private string Stage => Path.Combine(_root, StageFolder);
    private string Old => Path.Combine(_root, OldFolder);
    private string RewindPath => Path.Combine(_root, RewindFile);

    public bool HasStart => IsWholeSave(Start);

    /// <summary>A rewind was committed and has not arrived yet.</summary>
    public bool Pending => File.Exists(RewindPath);

    public string ReadRewind() => File.ReadAllText(RewindPath);

    /// <summary>Set the farm's first morning of Year 2 aside. A copy already there is kept: it was made on
    /// this same morning, and the game was quit before Year 2 began.</summary>
    public void KeepStart()
    {
        if (HasStart) return;
        if (!IsWholeSave(Farm)) throw new IOException($"The save {_name} is not complete, so it cannot be set aside.");
        string partial = Start + PartialSuffix;
        DeleteFolder(partial);
        CopyFolder(Farm, partial);
        DeleteFolder(Start);
        Directory.Move(partial, Start);
    }

    /// <summary>From here on the rewind always finishes, whatever happens to the game.</summary>
    public void Commit(string rewindJson)
    {
        if (!HasStart) throw new IOException($"{_name} has no complete copy of its first morning of Year 2.");
        // What an earlier rewind could not remove would be taken for the farm being left.
        ClearLeftovers();
        string partial = RewindPath + PartialSuffix;
        File.WriteAllText(partial, rewindJson);
        File.Move(partial, RewindPath, overwrite: true);
    }

    /// <summary>Put the first morning back in Saves. Only while the farm is not loaded.</summary>
    /// <param name="arrivedMark">Text only a save of the rewound farm holds: this rewind's own id.</param>
    public YearTwoRebuild Rebuild(string arrivedMark)
    {
        if (!Pending) return YearTwoRebuild.None;
        if (string.IsNullOrWhiteSpace(arrivedMark)) throw new ArgumentException("A rewind needs an id.", nameof(arrivedMark));
        if (IsWholeSave(Farm) && File.ReadAllText(Path.Combine(Farm, _name)).Contains(arrivedMark, StringComparison.Ordinal))
        {
            Finish();
            return YearTwoRebuild.AlreadyArrived;
        }

        // Before anything is moved: a damaged copy leaves the farm in Saves as it is.
        if (!HasStart) throw new IOException($"The copy of {_name}'s first morning of Year 2 is missing or damaged.");
        DeleteFolder(Stage);
        CopyFolder(Start, Stage);
        if (Directory.Exists(Farm))
        {
            // With the old farm already set aside, what is in Saves is an arrival that never finished.
            if (Directory.Exists(Old)) DeleteFolder(Farm);
            else Directory.Move(Farm, Old);
        }
        Directory.Move(Stage, Farm);
        return YearTwoRebuild.Rebuilt;
    }

    /// <summary>The rewound farm is saved. The rewind file goes first: without it the rest is only
    /// leftovers, which <see cref="ClearLeftovers"/> can remove at any later time.</summary>
    public void Finish()
    {
        File.Delete(RewindPath);
        ClearLeftovers();
    }

    public void ClearLeftovers()
    {
        if (Pending) return;
        DeleteFolder(Stage);
        DeleteFolder(Old);
    }

    /// <summary>Both files the game loads a farm from are there and written to their end.</summary>
    private bool IsWholeSave(string folder)
        => EndsWith(Path.Combine(folder, _name), SaveEnd) && EndsWith(Path.Combine(folder, InfoFile), InfoEnd);

    private static bool EndsWith(string path, string tag)
    {
        if (!File.Exists(path)) return false;
        using FileStream file = File.OpenRead(path);
        file.Seek(-Math.Min(TailBytes, file.Length), SeekOrigin.End);
        using var reader = new StreamReader(file);
        return reader.ReadToEnd().TrimEnd().EndsWith(tag, StringComparison.Ordinal);
    }

    private static void CopyFolder(string from, string to)
    {
        Directory.CreateDirectory(to);
        foreach (string file in Directory.GetFiles(from)) File.Copy(file, Path.Combine(to, Path.GetFileName(file)));
        foreach (string dir in Directory.GetDirectories(from)) CopyFolder(dir, Path.Combine(to, Path.GetFileName(dir)));
    }

    private static void DeleteFolder(string path)
    {
        if (Directory.Exists(path)) Directory.Delete(path, recursive: true);
    }
}
