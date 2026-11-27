namespace FIASCO.Core.Modules.Installers;

public enum InstallerKind
{
    /// <summary>.msi, .msp, .msix, .appx and their bundles.</summary>
    WindowsPackage,

    /// <summary>A .exe that installs something.</summary>
    SetupProgram,

    /// <summary>.iso or .img. Often an installer, not always.</summary>
    DiskImage
}

/// <summary>How sure the module is. Only Likely and Certain files are grouped by version.</summary>
public enum InstallerConfidence
{
    /// <summary>Only the file name suggests it.</summary>
    Possible,

    /// <summary>The program describes itself as a setup, or a weak sign was backed up by a download.</summary>
    Likely,

    /// <summary>Installer file type, or an installer tool's mark was found inside.</summary>
    Certain
}

/// <summary>What the module found out about one file, and why it thinks it's an installer.</summary>
public sealed class InstallerEvidence
{
    public InstallerEvidence(InstallerKind kind)
    {
        Kind = kind;
    }

    public InstallerKind Kind { get; }

    public InstallerConfidence? Confidence { get; private set; }

    public bool IsInstaller => Confidence != null;

    /// <summary>Plain-English reasons, shown under the file in the results.</summary>
    public List<string> Reasons { get; } = new();

    /// <summary>The program's own name for itself, if it has one.</summary>
    public string? ProductName { get; set; }

    public Version? Version { get; set; }

    /// <summary>Raise the confidence to at least this level and note why.</summary>
    public void Add(InstallerConfidence level, string reason)
    {
        if (Confidence == null || level > Confidence)
            Confidence = level;

        Reasons.Add(reason);
    }

    /// <summary>Move up one level (used when a download backs up a weak sign).</summary>
    public void Boost(string reason)
    {
        if (Confidence == InstallerConfidence.Possible)
            Confidence = InstallerConfidence.Likely;

        Reasons.Add(reason);
    }
}
