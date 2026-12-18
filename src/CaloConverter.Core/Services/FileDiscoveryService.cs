using CaloConverter.Core.Models;

namespace CaloConverter.Core.Services;

public sealed record DiscoveryResult(IReadOnlyList<ConversionInput> Items, int SkippedCount);

public static class FileDiscoveryService
{
    public static DiscoveryResult Discover(IEnumerable<string> paths)
    {
        var items = new List<ConversionInput>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        int skipped = 0;

        foreach (var rawPath in paths)
        {
            if (string.IsNullOrWhiteSpace(rawPath))
                continue;

            string fullPath;
            try
            {
                fullPath = Path.GetFullPath(rawPath);
            }
            catch
            {
                skipped++;
                continue;
            }

            if (Directory.Exists(fullPath))
            {
                var enumOptions = new EnumerationOptions
                {
                    RecurseSubdirectories = true,
                    IgnoreInaccessible = true,
                    AttributesToSkip = FileAttributes.System
                };

                try
                {
                    foreach (var file in Directory.EnumerateFiles(fullPath, "*", enumOptions))
                    {
                        if (!SupportedFormats.IsSupported(file))
                            continue;

                        var normalized = Path.GetFullPath(file);
                        if (seen.Add(normalized))
                        {
                            items.Add(new ConversionInput(normalized, fullPath));
                        }
                    }
                }
                catch
                {
                    // Skip unreadable directories gracefully
                }
            }
            else if (File.Exists(fullPath))
            {
                if (!SupportedFormats.IsSupported(fullPath))
                {
                    skipped++;
                    continue;
                }

                if (seen.Add(fullPath))
                {
                    items.Add(new ConversionInput(fullPath, null));
                }
            }
        }

        return new DiscoveryResult(items, skipped);
    }
}
