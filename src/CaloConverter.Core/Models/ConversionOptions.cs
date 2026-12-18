namespace CaloConverter.Core.Models;

public enum OutputLocationMode
{
    SameAsSource,
    CustomFolder
}

public sealed record ConversionOptions
{
    public int Quality { get; init; } = 80;
    public bool Lossless { get; init; } = false;

    public OutputLocationMode OutputMode { get; init; } = OutputLocationMode.SameAsSource;
    public string? CustomOutputFolder { get; init; }
    public bool PreserveSubfolders { get; init; } = true;

    public bool ResizeEnabled { get; init; } = false;
    public int? MaxWidth { get; init; }
    public int? MaxHeight { get; init; }

    public bool StripMetadata { get; init; } = true;
    public bool OverwriteExisting { get; init; } = false;
    public bool DeleteOriginals { get; init; } = false;

    public int MaxParallelism { get; init; } = Math.Clamp(Environment.ProcessorCount, 1, 8);
}

public sealed record ConversionInput(string SourcePath, string? SourceRootFolder = null);
