namespace FIASCO.Core.Scanning;

public enum ScanStage
{
    ListingFiles,
    RunningModule,
    Complete
}

/// <summary>
/// A progress update from the scan engine or a module.
/// Total is 0 when the total is not known yet (for example while listing files).
/// </summary>
public sealed record ScanProgress(
    ScanStage Stage,
    string Message,
    int Processed,
    int Total,
    string? ModuleId = null)
{
    public double? Percent => Total > 0 ? Processed * 100.0 / Total : null;
}
