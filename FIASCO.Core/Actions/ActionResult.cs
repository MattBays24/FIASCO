namespace FIASCO.Core.Actions;

public class ActionResult
{
    public int ProcessedCount { get; set; }

    public int FailedCount { get; set; }

    public int SkippedCount { get; set; }

    public long BytesRecovered { get; set; }

    public List<string> Errors { get; } = new();

    /// <summary>Paths that were removed, so the results list can drop them without a rescan.</summary>
    public List<string> RemovedPaths { get; } = new();
}
