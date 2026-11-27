namespace FIASCO.Services;

public static class FileSizeFormatter
{
    private static readonly string[] Units = { "bytes", "KB", "MB", "GB", "TB", "PB" };

    public static string Format(long bytes)
    {
        double size = bytes;
        int unitIndex = 0;

        while (size >= 1024 && unitIndex < Units.Length - 1)
        {
            size /= 1024;
            unitIndex++;
        }

        return $"{size:N2} {Units[unitIndex]}";
    }
}
