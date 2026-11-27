using FIASCO.Core.Actions;
using FIASCO.Core.Hashing;
using FIASCO.Core.Modules;
using FIASCO.Core.Scanning;

namespace FIASCO.Core.Tests;

public class ResultGroupAndActionTests
{
    private static ResultGroup DuplicateGroup(params string[] paths) => new(
        "duplicates",
        "test",
        paths.Select((path, index) => new ResultItem(
            FileEntry.FromFileInfo(new FileInfo(path)), isKept: index == 0)),
        SuggestedAction.Recycle,
        verifyContentMatchesKeeper: true);

    // Permanent delete stands in for the Recycle Bin so tests run anywhere.
    private static FileActionService Service() => new(new FileHasher())
    {
        RemoveFile = (path, _) => File.Delete(path)
    };

    [Fact]
    public void Group_with_nothing_kept_counts_every_file()
    {
        using var temp = new TempFolder();
        var group = DuplicateGroup(temp.Write("a.txt", "x"), temp.Write("b.txt", "x"));

        foreach (var item in group.Items)
            item.IsKept = false;

        Assert.Equal(2, group.ItemsToProcess.Count);
        Assert.Equal(2, group.RecoverableBytes);
    }

    [Fact]
    public void Skipped_group_counts_as_zero()
    {
        using var temp = new TempFolder();
        var group = DuplicateGroup(temp.Write("a.txt", "x"), temp.Write("b.txt", "x"));
        group.IsSkipped = true;

        Assert.Empty(group.ItemsToProcess);
        Assert.Equal(0, group.RecoverableBytes);
    }

    [Fact]
    public void Skipped_group_is_not_touched()
    {
        using var temp = new TempFolder();
        string a = temp.Write("a.txt", "x");
        string b = temp.Write("b.txt", "x");
        var group = DuplicateGroup(a, b);

        foreach (var item in group.Items)
            item.IsKept = false;
        group.IsSkipped = true;

        var result = Service().RemoveUnkeptItems(new[] { group }, RemoveMode.Permanent);

        Assert.True(File.Exists(a));
        Assert.True(File.Exists(b));
        Assert.Equal(0, result.ProcessedCount);
        Assert.Equal(2, result.SkippedCount);
    }

    [Fact]
    public void Group_with_nothing_kept_removes_every_file()
    {
        using var temp = new TempFolder();
        string a = temp.Write("a.txt", "x");
        string b = temp.Write("b.txt", "x");
        var group = DuplicateGroup(a, b);

        foreach (var item in group.Items)
            item.IsKept = false;

        var result = Service().RemoveUnkeptItems(new[] { group }, RemoveMode.Permanent);

        Assert.False(File.Exists(a));
        Assert.False(File.Exists(b));
        Assert.Equal(2, result.ProcessedCount);
        Assert.Equal(0, result.FailedCount);
    }

    [Fact]
    public void Removes_unkept_copies_and_reports_paths()
    {
        using var temp = new TempFolder();
        string a = temp.Write("a.txt", "hello");
        string b = temp.Write("b.txt", "hello");
        string c = temp.Write("c.txt", "hello");

        var result = Service().RemoveUnkeptItems(new[] { DuplicateGroup(a, b, c) }, RemoveMode.Permanent);

        Assert.True(File.Exists(a));
        Assert.False(File.Exists(b));
        Assert.False(File.Exists(c));
        Assert.Equal(2, result.ProcessedCount);
        Assert.Equal(10, result.BytesRecovered);
        Assert.Equal(new[] { b, c }, result.RemovedPaths);
    }

    [Fact]
    public void File_changed_since_scan_is_not_removed()
    {
        using var temp = new TempFolder();
        string a = temp.Write("a.txt", "hello");
        string b = temp.Write("b.txt", "hello");
        var group = DuplicateGroup(a, b);

        File.WriteAllText(b, "HELLO"); // edited after the scan

        var result = Service().RemoveUnkeptItems(new[] { group }, RemoveMode.Permanent);

        Assert.True(File.Exists(b));
        Assert.Equal(1, result.FailedCount);
    }
}
