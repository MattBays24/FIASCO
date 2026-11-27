namespace FIASCO.Core.Modules.Installers;

public sealed class InstallersOptions
{
    /// <summary>Look inside programs for installer-tool marks (layer 4). The slowest layer.</summary>
    public bool CheckFingerprints { get; init; } = true;

    /// <summary>Include .iso and .img disk images, in a group of their own.</summary>
    public bool IncludeDiskImages { get; init; } = true;
}
