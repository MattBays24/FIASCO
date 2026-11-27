using FIASCO.Core.Modules.Installers;
using FIASCO.Core.Safety;

namespace FIASCO.Core.Tests;

public class ProtectedLocationsTests
{
    // No known folders: only the "folder name" rules apply, so these run the same on any PC.
    private static readonly ProtectedLocations NamesOnly = new(Array.Empty<string>());

    [Theory]
    [InlineData(@"C:\Windows\Installer\1a2b3c.msi")]
    [InlineData(@"c:\windows\Installer\$PatchCache$\x.msp")]
    [InlineData(@"D:\Windows\System32\setup.exe")]
    [InlineData(@"C:\Program Files\App\setup.exe")]
    [InlineData(@"E:\Program Files (x86)\Game\_CommonRedist\vcredist_x64.exe")]
    [InlineData(@"C:\ProgramData\Package Cache\{guid}\vs_setup.exe")]
    [InlineData(@"C:\Users\M\AppData\Local\Temp\setup.exe")]
    [InlineData(@"C:\Users\Someone Else\AppData\Roaming\App\installer.exe")]
    [InlineData(@"D:\Stuff\Package Cache\bundle.exe")]
    [InlineData(@"D:\SteamLibrary\steamapps\common\Game\setup.exe")]
    [InlineData(@"C:\$Recycle.Bin\S-1-5\setup.exe")]
    [InlineData(@"\\server\share\Windows\Installer\x.msi")]
    public void Protected_folders_are_protected(string path)
    {
        Assert.True(NamesOnly.IsProtected(path, out string reason));
        Assert.NotEmpty(reason);
    }

    [Theory]
    [InlineData(@"C:\Users\M\Downloads\setup.exe")]
    [InlineData(@"D:\Installers\VSCodeUserSetup-x64-1.90.2.exe")]
    [InlineData(@"C:\Users\M\Desktop\Windows stuff\setup.exe")]
    [InlineData(@"D:\Backups\Program Files copy\setup.exe")]
    public void Ordinary_folders_are_not_protected(string path)
    {
        Assert.False(NamesOnly.IsProtected(path));
    }

    [Fact]
    public void Known_folders_from_the_pc_are_protected()
    {
        var locations = new ProtectedLocations(new[] { @"F:\Apps\" });

        Assert.True(locations.IsProtected(@"F:\Apps\setup.exe"));
        Assert.True(locations.IsProtected(@"f:/apps/tool/setup.exe"));
        Assert.False(locations.IsProtected(@"F:\Apps2\setup.exe")); // Same start, different folder
    }

    [Theory]
    [InlineData("unins000.exe", true)]
    [InlineData("unins001.exe", true)]
    [InlineData("uninstall.exe", true)]
    [InlineData("Uninstall Foo.exe", true)]
    [InlineData("uninst.exe", true)]
    [InlineData("foo-uninstaller.exe", true)]
    [InlineData("setup.exe", false)]
    [InlineData("installer.exe", false)]
    public void Uninstallers_are_recognised(string name, bool expected)
    {
        Assert.Equal(expected, InstallerSafety.IsUninstaller(name));
    }
}
