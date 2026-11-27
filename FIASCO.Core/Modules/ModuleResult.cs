namespace FIASCO.Core.Modules;

/// <summary>Everything one module found in one scan.</summary>
public sealed record ModuleResult(
    string ModuleId,
    string ModuleName,
    IReadOnlyList<ResultGroup> Groups,
    int FailedFiles = 0,
    string? Note = null)
{
    public long RecoverableBytes => Groups.Sum(group => group.RecoverableBytes);

    public int SelectedCount => Groups.Sum(group => group.ItemsToProcess.Count);
}
