using System.Diagnostics;
using FIASCO.Core.Modules;

namespace FIASCO.Core.Scanning;

public sealed record ScanReport(
    string Root,
    int FilesScanned,
    int FailedDirectories,
    int SkippedCloudFiles,
    IReadOnlyList<ModuleResult> Results)
{
    public int FailedFiles => Results.Sum(result => result.FailedFiles);
}

/// <summary>
/// Runs one scan: walks the folder once, hands every file to each enabled
/// module, then lets each module finish its work and collects the results.
/// </summary>
public sealed class ScanEngine
{
    private readonly Func<FileScanner> _scannerFactory;

    public ScanEngine(Func<FileScanner>? scannerFactory = null)
    {
        _scannerFactory = scannerFactory ?? (() => new FileScanner());
    }

    /// <summary>Minimum time between progress updates, so the UI isn't flooded.</summary>
    public TimeSpan ProgressInterval { get; init; } = TimeSpan.FromMilliseconds(150);

    public Task<ScanReport> RunAsync(
        string root,
        IReadOnlyList<IScanModule> modules,
        IProgress<ScanProgress>? progress = null,
        CancellationToken ct = default)
    {
        if (modules.Count == 0)
            throw new ArgumentException("Select at least one module to scan with.", nameof(modules));

        return Task.Run(async () =>
        {
            var throttled = progress == null ? null : new ThrottledProgress(progress, ProgressInterval);
            var scanner = _scannerFactory();
            int filesScanned = 0;

            foreach (var file in scanner.Walk(root, ct))
            {
                filesScanned++;

                foreach (var module in modules)
                    module.OnFile(file);

                throttled?.Report(new ScanProgress(
                    ScanStage.ListingFiles,
                    $"Listing files: {filesScanned:N0} found",
                    filesScanned,
                    0));
            }

            var results = new List<ModuleResult>(modules.Count);

            foreach (var module in modules)
            {
                ct.ThrowIfCancellationRequested();

                throttled?.Report(new ScanProgress(
                    ScanStage.RunningModule, $"{module.Name}: starting", 0, 0, module.Id), force: true);

                results.Add(await module.CompleteAsync(throttled, ct).ConfigureAwait(false));
            }

            throttled?.Report(new ScanProgress(
                ScanStage.Complete,
                $"Scan complete. Checked {filesScanned:N0} files.",
                filesScanned,
                filesScanned), force: true);

            return new ScanReport(
                root,
                filesScanned,
                scanner.FailedDirectories,
                scanner.SkippedCloudFiles,
                results);
        }, ct);
    }

    /// <summary>Passes on at most one update per interval, plus any forced ones.</summary>
    private sealed class ThrottledProgress : IProgress<ScanProgress>
    {
        private readonly IProgress<ScanProgress> _inner;
        private readonly long _intervalTicks;
        private long _lastReport = long.MinValue;

        public ThrottledProgress(IProgress<ScanProgress> inner, TimeSpan interval)
        {
            _inner = inner;
            _intervalTicks = (long)(interval.TotalSeconds * Stopwatch.Frequency);
        }

        public void Report(ScanProgress value) => Report(value, force: false);

        public void Report(ScanProgress value, bool force)
        {
            long now = Stopwatch.GetTimestamp();
            long last = Interlocked.Read(ref _lastReport);

            if (!force && last != long.MinValue && now - last < _intervalTicks)
                return;

            Interlocked.Exchange(ref _lastReport, now);
            _inner.Report(value);
        }
    }
}
