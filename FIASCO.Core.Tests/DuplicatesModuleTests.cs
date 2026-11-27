using FIASCO.Core.Hashing;
using FIASCO.Core.Modules;
using FIASCO.Core.Modules.Duplicates;
using FIASCO.Core.Scanning;

namespace FIASCO.Core.Tests;

public class DuplicatesModuleTests
{
    private static Task<ScanReport> Scan(string root) =>
        new ScanEngine().RunAsync(root, new IScanModule[] { new DuplicatesModule(new FileHasher()) });

    [Fact]
    public async Task Finds_identical_files_in_different_folders()
    {
        using var temp = new TempFolder();
        temp.Write("a/photo.jpg", "same contents");
        temp.Write("b/photo copy.jpg", "same contents");
        temp.Write("c/other.jpg", "different!!!!");

        var report = await Scan(temp.Path);

        var group = Assert.Single(report.Results.Single().Groups);
        Assert.Equal(2, group.Items.Count);
        Assert.Equal(3, report.FilesScanned);
    }

    [Fact]
    public async Task Ignores_empty_files()
    {
        using var temp = new TempFolder();
        temp.Write("one.txt", "");
        temp.Write("two.txt", "");
        temp.Write("three.txt", "");

        var report = await Scan(temp.Path);

        Assert.Empty(report.Results.Single().Groups);
    }

    [Fact]
    public async Task Same_size_but_different_ends_are_not_duplicates()
    {
        using var temp = new TempFolder();
        var a = new byte[300_000];
        var b = new byte[300_000];
        b[^1] = 1; // differs only in the last byte

        temp.Write("a.bin", a);
        temp.Write("b.bin", b);

        var report = await Scan(temp.Path);

        Assert.Empty(report.Results.Single().Groups);
    }

    [Fact]
    public async Task Same_ends_but_different_middle_are_not_duplicates()
    {
        using var temp = new TempFolder();
        var a = new byte[300_000];
        var b = new byte[300_000];
        b[150_000] = 1; // partial hash matches, full hash must not

        temp.Write("a.bin", a);
        temp.Write("b.bin", b);

        var report = await Scan(temp.Path);

        Assert.Empty(report.Results.Single().Groups);
    }

    [Fact]
    public async Task Large_identical_files_are_grouped()
    {
        using var temp = new TempFolder();
        var data = new byte[300_000];
        new Random(42).NextBytes(data);

        temp.Write("a.bin", data);
        temp.Write("b.bin", data);
        temp.Write("c.bin", data);

        var report = await Scan(temp.Path);

        var group = Assert.Single(report.Results.Single().Groups);
        Assert.Equal(3, group.Items.Count);
        Assert.Equal(2L * 300_000, group.RecoverableBytes);
    }

    [Fact]
    public async Task First_copy_is_kept_by_default()
    {
        using var temp = new TempFolder();
        temp.Write("a.txt", "x");
        temp.Write("b.txt", "x");

        var report = await Scan(temp.Path);
        var group = report.Results.Single().Groups.Single();

        Assert.Single(group.KeptItems);
        Assert.Single(group.ItemsToProcess);
    }

    [Fact]
    public async Task Cancelling_stops_the_scan()
    {
        using var temp = new TempFolder();
        for (int i = 0; i < 50; i++)
            temp.Write($"f{i}.txt", "x");

        using var cts = new CancellationTokenSource();
        cts.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            new ScanEngine().RunAsync(
                temp.Path,
                new IScanModule[] { new DuplicatesModule(new FileHasher()) },
                ct: cts.Token));
    }
}
