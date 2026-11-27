using System.Text;
using FIASCO.Core.Actions;
using FIASCO.Core.Hashing;
using FIASCO.Core.Modules;
using FIASCO.Core.Modules.Installers;
using FIASCO.Core.Safety;
using FIASCO.Core.Scanning;

namespace FIASCO.Core.Tests;

public class InstallersModuleTests
{
    /// <summary>Stands in for Windows' details reader: details are looked up by file name.</summary>
    private sealed class FakeDetails : IExeDetailsReader
    {
        public Dictionary<string, ExeDetails> ByName { get; } = new(StringComparer.OrdinalIgnoreCase);

        public ExeDetails? Read(string path) => ByName.GetValueOrDefault(Path.GetFileName(path));
    }

    private static ExeDetails Details(string product, string description, string version) =>
        new(product, description, null, null, null, version, version);

    private static async Task<ModuleResult> Scan(string root, IExeDetailsReader details, ProtectedLocations? locations = null)
    {
        var module = new InstallersModule(details, locations ?? new ProtectedLocations(Array.Empty<string>()));

        foreach (var file in new FileScanner().Walk(root))
            module.OnFile(file);

        return await module.CompleteAsync(null, CancellationToken.None);
    }

    private static IEnumerable<string> AllNames(ModuleResult result) =>
        result.Groups.SelectMany(group => group.Items).Select(item => item.File.Name);

    // A tiny fake program: "MZ", then a marker somewhere after the header.
    private static byte[] FakeProgram(string marker = "")
    {
        var bytes = new byte[8192];
        bytes[0] = (byte)'M';
        bytes[1] = (byte)'Z';
        Encoding.ASCII.GetBytes(marker).CopyTo(bytes, 6000); // Past the first read, to test the search
        return bytes;
    }

    [Fact]
    public async Task Msi_files_are_found()
    {
        using var temp = new TempFolder();
        temp.Write("Downloads/thing.msi", "x");

        var result = await Scan(temp.Path, new FakeDetails());

        Assert.Contains("thing.msi", AllNames(result));
    }

    [Fact]
    public async Task Protected_folders_are_never_listed()
    {
        using var temp = new TempFolder();
        temp.Write("Windows/Installer/cached.msi", "x");
        temp.Write("Program Files/App/setup.exe", FakeProgram("NullsoftInst"));
        temp.Write("Mine/keep.msi", "x");

        // Treat the temp folder like a drive: protect its Windows and Program Files folders.
        var locations = new ProtectedLocations(new[]
        {
            Path.Combine(temp.Path, "Windows"),
            Path.Combine(temp.Path, "Program Files"),
        });

        var result = await Scan(temp.Path, new FakeDetails(), locations);

        Assert.Equal(new[] { "keep.msi" }, AllNames(result));
        Assert.Contains("2 file(s) were left out", result.Note);
    }

    [Fact]
    public async Task Program_folders_with_an_uninstaller_are_never_listed()
    {
        using var temp = new TempFolder();
        temp.Write("Games/Game/unins000.exe", FakeProgram("Inno Setup"));
        temp.Write("Games/Game/redist/vcredist_x64.exe", FakeProgram("NullsoftInst"));
        temp.Write("Games/Game/setup.exe", FakeProgram("NullsoftInst"));
        temp.Write("Downloads/other-setup.exe", FakeProgram("NullsoftInst"));

        var result = await Scan(temp.Path, new FakeDetails());

        Assert.Equal(new[] { "other-setup.exe" }, AllNames(result));
    }

    [Fact]
    public async Task Ordinary_programs_are_not_listed()
    {
        using var temp = new TempFolder();
        temp.Write("Tools/notepad.exe", FakeProgram());

        var details = new FakeDetails();
        details.ByName["notepad.exe"] = Details("Notepad", "Text editor", "1.0");

        var result = await Scan(temp.Path, details);

        Assert.Empty(result.Groups);
    }

    [Theory]
    [InlineData("NullsoftInst", "NSIS")]
    [InlineData("Inno Setup", "Inno Setup")]
    [InlineData("InstallShield", "InstallShield")]
    public async Task Installer_tool_marks_are_found(string marker, string tool)
    {
        using var temp = new TempFolder();
        temp.Write("Stuff/vlc-3.0.20-win64.exe", FakeProgram(marker)); // No "setup" in the name

        var result = await Scan(temp.Path, new FakeDetails());

        var item = Assert.Single(result.Groups.SelectMany(group => group.Items));
        Assert.Contains($"Built with {tool}", item.Note);
    }

    [Fact]
    public async Task Versions_of_one_program_keep_only_the_newest()
    {
        using var temp = new TempFolder();
        temp.Write("Installers/VSCodeUserSetup-x64-1.85.0.exe", FakeProgram());
        temp.Write("Installers/VSCodeUserSetup-x64-1.90.2.exe", FakeProgram());
        temp.Write("Installers/VSCodeUserSetup-x64-1.9.0.exe", FakeProgram());

        var details = new FakeDetails();
        details.ByName["VSCodeUserSetup-x64-1.85.0.exe"] = Details("Microsoft Visual Studio Code (User)", "Visual Studio Code Setup", "1.85.0");
        details.ByName["VSCodeUserSetup-x64-1.90.2.exe"] = Details("Microsoft Visual Studio Code (User)", "Visual Studio Code Setup", "1.90.2");
        details.ByName["VSCodeUserSetup-x64-1.9.0.exe"] = Details("Microsoft Visual Studio Code (User)", "Visual Studio Code Setup", "1.9.0");

        var result = await Scan(temp.Path, details);

        var group = Assert.Single(result.Groups);
        Assert.True(group.SkipProtectedLocations);

        var kept = Assert.Single(group.KeptItems);
        Assert.Equal("VSCodeUserSetup-x64-1.90.2.exe", kept.File.Name); // 1.90 is newer than 1.9 and 1.85
        Assert.Equal(2, group.ItemsToProcess.Count);
    }

    [Fact]
    public async Task Single_installers_and_name_only_matches_are_kept_by_default()
    {
        using var temp = new TempFolder();
        temp.Write("Stuff/thing.msi", "x");
        temp.Write("Stuff/setup.exe", FakeProgram());   // Name only
        temp.Write("Stuff/disk.iso", "x");

        var result = await Scan(temp.Path, new FakeDetails());

        Assert.Equal(3, result.Groups.Count);
        Assert.All(result.Groups.SelectMany(group => group.Items), item => Assert.True(item.IsKept));
        Assert.Contains(result.Groups, group => group.Title.StartsWith("Might be installers"));
        Assert.Contains(result.Groups, group => group.Title.StartsWith("Disk images"));
    }

    [Fact]
    public async Task Downloads_are_noted_with_their_site()
    {
        using var temp = new TempFolder();
        string path = temp.Write("Stuff/thing.msi", "x");

        // On Windows this is the hidden Zone.Identifier stream. Elsewhere it's a plain file
        // with the same name, which reads the same way, so the test runs anywhere.
        File.WriteAllText(path + ":Zone.Identifier",
            "[ZoneTransfer]\r\nZoneId=3\r\nReferrerUrl=https://example.com/download\r\nHostUrl=https://cdn.example.net/thing.msi\r\n");

        var result = await Scan(temp.Path, new FakeDetails());

        var item = Assert.Single(result.Groups.SelectMany(group => group.Items));
        Assert.Contains("Downloaded from example.com", item.Note);
    }

    [Fact]
    public void Action_layer_refuses_files_in_protected_folders()
    {
        using var temp = new TempFolder();
        string keeper = temp.Write("Safe/new.msi", "new");
        string protectedFile = temp.Write("Locked/old.msi", "old");

        var group = new ResultGroup(
            InstallersModule.ModuleId,
            "test",
            new[]
            {
                new ResultItem(FileEntry.FromFileInfo(new FileInfo(keeper)), isKept: true),
                new ResultItem(FileEntry.FromFileInfo(new FileInfo(protectedFile)), isKept: false),
            },
            SuggestedAction.Recycle,
            skipProtectedLocations: true);

        var service = new FileActionService(new FileHasher())
        {
            RemoveFile = (path, _) => File.Delete(path),
            ProtectedLocations = new ProtectedLocations(new[] { Path.Combine(temp.Path, "Locked") }),
        };

        var result = service.RemoveUnkeptItems(new[] { group }, RemoveMode.Permanent);

        Assert.True(File.Exists(protectedFile));
        Assert.Equal(0, result.ProcessedCount);
        Assert.Equal(1, result.SkippedCount);
    }

    [Fact]
    public void Wix_bundles_are_found_by_their_section()
    {
        // A minimal program header with one section named ".wixburn".
        var header = new byte[1024];
        header[0] = (byte)'M';
        header[1] = (byte)'Z';
        BitConverter.GetBytes(0x80).CopyTo(header, 0x3C);
        Encoding.ASCII.GetBytes("PE\0\0").CopyTo(header, 0x80);
        BitConverter.GetBytes((ushort)1).CopyTo(header, 0x80 + 6);   // One section
        BitConverter.GetBytes((ushort)0).CopyTo(header, 0x80 + 20);  // No optional header
        Encoding.ASCII.GetBytes(".wixburn").CopyTo(header, 0x80 + 24);

        using var temp = new TempFolder();
        string path = temp.Write("bundle.exe", header);

        Assert.Equal("WiX", InstallerFingerprints.Detect(path));
    }
}
