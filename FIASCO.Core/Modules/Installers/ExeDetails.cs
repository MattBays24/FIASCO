using System.Diagnostics;

namespace FIASCO.Core.Modules.Installers;

/// <summary>
/// The details a Windows program carries about itself (layer 2): the
/// "Details" tab you see in a file's Properties in Explorer.
/// </summary>
public sealed record ExeDetails(
    string? ProductName,
    string? FileDescription,
    string? OriginalFilename,
    string? InternalName,
    string? Comments,
    string? ProductVersion,
    string? FileVersion);

/// <summary>Reads <see cref="ExeDetails"/>. Swappable so tests don't need real programs.</summary>
public interface IExeDetailsReader
{
    /// <summary>Null when the file has no details or can't be read.</summary>
    ExeDetails? Read(string path);
}

/// <summary>
/// Uses Windows' own reader. It only reads the small details block,
/// not the whole file, so it's quick.
/// </summary>
public sealed class FileVersionInfoReader : IExeDetailsReader
{
    public ExeDetails? Read(string path)
    {
        try
        {
            var info = FileVersionInfo.GetVersionInfo(path);

            return new ExeDetails(
                info.ProductName,
                info.FileDescription,
                info.OriginalFilename,
                info.InternalName,
                info.Comments,
                info.ProductVersion,
                info.FileVersion);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return null;
        }
    }
}
