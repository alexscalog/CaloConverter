namespace CaloConverter.Core.Models;

public enum ConversionStatus
{
    Pending,
    Converting,
    Completed,
    Failed,
    Canceled
}

public sealed record ConversionItemResult
{
    public required string SourcePath { get; init; }
    public string? OutputPath { get; init; }
    public required ConversionStatus Status { get; init; }
    public long OriginalBytes { get; init; }
    public long OutputBytes { get; init; }
    public string? ErrorMessage { get; init; }
    public TimeSpan Elapsed { get; init; }

    public long SavedBytes => Status == ConversionStatus.Completed ? OriginalBytes - OutputBytes : 0;

    public double SavedPercent =>
        Status == ConversionStatus.Completed && OriginalBytes > 0
            ? (double)(OriginalBytes - OutputBytes) / OriginalBytes * 100.0
            : 0.0;
}

public static class ByteSizeFormatter
{
    private static readonly string[] Units = ["B", "KB", "MB", "GB"];

    public static string Format(long bytes)
    {
        var negative = bytes < 0;
        double value = Math.Abs(bytes);
        int unitIndex = 0;

        while (value >= 1024.0 && unitIndex < Units.Length - 1)
        {
            value /= 1024.0;
            unitIndex++;
        }

        string formatted = unitIndex == 0
            ? $"{value:0} {Units[unitIndex]}"
            : $"{value:0.#} {Units[unitIndex]}";

        return negative ? $"-{formatted}" : formatted;
    }
}
