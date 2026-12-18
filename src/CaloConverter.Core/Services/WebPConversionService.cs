using System.Diagnostics;
using CaloConverter.Core.Models;
using ImageMagick;

namespace CaloConverter.Core.Services;

public sealed class WebPConversionService
{
    private readonly object _pathLock = new();

    public async Task<IReadOnlyList<ConversionItemResult>> ConvertBatchAsync(
        IReadOnlyList<ConversionInput> inputs,
        ConversionOptions options,
        Action<ConversionInput>? onItemStarted = null,
        Action<ConversionItemResult>? onItemCompleted = null,
        CancellationToken cancellationToken = default)
    {
        if (inputs.Count == 0)
            return Array.Empty<ConversionItemResult>();

        var reservedOutputs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var results = new ConversionItemResult[inputs.Count];

        var parallelOptions = new ParallelOptions
        {
            MaxDegreeOfParallelism = Math.Clamp(options.MaxParallelism, 1, 8),
            CancellationToken = cancellationToken
        };

        try
        {
            await Parallel.ForEachAsync(
                Enumerable.Range(0, inputs.Count),
                parallelOptions,
                async (index, ct) =>
                {
                    var input = inputs[index];
                    onItemStarted?.Invoke(input);

                    var result = await Task.Run(
                        () => ConvertSingleInternal(input, options, reservedOutputs, ct),
                        ct).ConfigureAwait(false);

                    results[index] = result;
                    onItemCompleted?.Invoke(result);
                }).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            for (int i = 0; i < inputs.Count; i++)
            {
                if (results[i] is null)
                {
                    var canceled = new ConversionItemResult
                    {
                        SourcePath = inputs[i].SourcePath,
                        Status = ConversionStatus.Canceled,
                        OriginalBytes = GetFileLengthSafe(inputs[i].SourcePath)
                    };
                    results[i] = canceled;
                    onItemCompleted?.Invoke(canceled);
                }
            }
        }

        return results;
    }

    public ConversionItemResult ConvertSingle(
        ConversionInput input,
        ConversionOptions options,
        CancellationToken cancellationToken = default)
    {
        return ConvertSingleInternal(input, options, new HashSet<string>(StringComparer.OrdinalIgnoreCase), cancellationToken);
    }

    private ConversionItemResult ConvertSingleInternal(
        ConversionInput input,
        ConversionOptions options,
        HashSet<string> reservedOutputs,
        CancellationToken cancellationToken)
    {
        var sw = Stopwatch.StartNew();
        long originalBytes = GetFileLengthSafe(input.SourcePath);

        if (cancellationToken.IsCancellationRequested)
        {
            return new ConversionItemResult
            {
                SourcePath = input.SourcePath,
                Status = ConversionStatus.Canceled,
                OriginalBytes = originalBytes,
                Elapsed = sw.Elapsed
            };
        }

        if (!File.Exists(input.SourcePath))
        {
            return new ConversionItemResult
            {
                SourcePath = input.SourcePath,
                Status = ConversionStatus.Failed,
                OriginalBytes = 0,
                ErrorMessage = "El archivo original no existe.",
                Elapsed = sw.Elapsed
            };
        }

        string? tempPath = null;
        try
        {
            string outputPath = ReserveOutputPath(input, options, reservedOutputs);
            string? outputDir = Path.GetDirectoryName(outputPath);
            if (!string.IsNullOrWhiteSpace(outputDir))
            {
                Directory.CreateDirectory(outputDir);
            }

            tempPath = Path.Combine(
                outputDir ?? Path.GetTempPath(),
                $".caloconv_{Guid.NewGuid():N}.webp.tmp");

            cancellationToken.ThrowIfCancellationRequested();
            EncodeToWebP(input.SourcePath, tempPath, options, cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();

            var tempInfo = new FileInfo(tempPath);
            if (!tempInfo.Exists || tempInfo.Length == 0)
            {
                throw new InvalidOperationException("El archivo WebP generado está vacío.");
            }

            File.Move(tempPath, outputPath, overwrite: true);
            tempPath = null;

            long outputBytes = GetFileLengthSafe(outputPath);

            if (options.DeleteOriginals &&
                outputBytes > 0 &&
                !string.Equals(
                    Path.GetFullPath(input.SourcePath),
                    Path.GetFullPath(outputPath),
                    StringComparison.OrdinalIgnoreCase))
            {
                try
                {
                    File.Delete(input.SourcePath);
                }
                catch
                {
                    // Conversion succeeded; ignore if original is locked
                }
            }

            sw.Stop();
            return new ConversionItemResult
            {
                SourcePath = input.SourcePath,
                OutputPath = outputPath,
                Status = ConversionStatus.Completed,
                OriginalBytes = originalBytes,
                OutputBytes = outputBytes,
                Elapsed = sw.Elapsed
            };
        }
        catch (OperationCanceledException)
        {
            CleanupTempFile(tempPath);
            sw.Stop();
            return new ConversionItemResult
            {
                SourcePath = input.SourcePath,
                Status = ConversionStatus.Canceled,
                OriginalBytes = originalBytes,
                Elapsed = sw.Elapsed
            };
        }
        catch (Exception ex)
        {
            CleanupTempFile(tempPath);
            sw.Stop();
            return new ConversionItemResult
            {
                SourcePath = input.SourcePath,
                Status = ConversionStatus.Failed,
                OriginalBytes = originalBytes,
                ErrorMessage = SimplifyErrorMessage(ex),
                Elapsed = sw.Elapsed
            };
        }
    }

    private static void EncodeToWebP(
        string sourcePath,
        string tempOutputPath,
        ConversionOptions options,
        CancellationToken cancellationToken)
    {
        var ext = Path.GetExtension(sourcePath).ToLowerInvariant();

        // Preserve animation for multi-frame GIF / WebP / APNG
        if (ext is ".gif" or ".webp" or ".apng")
        {
            using var collection = new MagickImageCollection(sourcePath);
            if (collection.Count > 1)
            {
                collection.Coalesce();
                foreach (var frame in collection)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    PrepareImage(frame, options);
                }

                collection.Write(tempOutputPath, MagickFormat.WebP);
                return;
            }
        }

        // Pick the highest-resolution frame for ICO / CUR icon containers
        if (ext is ".ico" or ".cur")
        {
            using var collection = new MagickImageCollection(sourcePath);
            if (collection.Count > 0)
            {
                var best = collection
                    .OrderByDescending(f => (long)f.Width * f.Height)
                    .First();

                PrepareImage(best, options);
                best.Write(tempOutputPath, MagickFormat.WebP);
                return;
            }
        }

        MagickReadSettings? readSettings = null;
        if (ext is ".svg" or ".svgz")
        {
            readSettings = new MagickReadSettings
            {
                BackgroundColor = MagickColors.Transparent,
                Density = new Density(150, 150)
            };
        }

        using var image = readSettings is not null
            ? new MagickImage(sourcePath, readSettings)
            : new MagickImage(sourcePath);

        cancellationToken.ThrowIfCancellationRequested();
        PrepareImage(image, options);
        image.Write(tempOutputPath, MagickFormat.WebP);
    }

    private static void PrepareImage(IMagickImage<byte> image, ConversionOptions options)
    {
        // Bake EXIF orientation into pixels before any metadata stripping
        image.AutoOrient();

        if (options.ResizeEnabled)
        {
            uint maxW = options.MaxWidth is > 0 ? (uint)options.MaxWidth.Value : 0u;
            uint maxH = options.MaxHeight is > 0 ? (uint)options.MaxHeight.Value : 0u;

            if (maxW > 0 || maxH > 0)
            {
                // Shrink-only proportional resize ('>' modifier)
                var geometry = new MagickGeometry(maxW, maxH)
                {
                    Greater = true,
                    IgnoreAspectRatio = false
                };
                image.Resize(geometry);
            }
        }

        if (options.StripMetadata)
        {
            var iccProfile = image.GetColorProfile();
            image.Strip();
            if (iccProfile is not null)
            {
                image.SetProfile(iccProfile);
            }
        }

        image.Format = MagickFormat.WebP;
        image.Quality = options.Lossless
            ? 100u
            : (uint)Math.Clamp(options.Quality, 1, 100);

        image.Settings.SetDefine(MagickFormat.WebP, "method", "4");
        if (options.Lossless)
        {
            image.Settings.SetDefine(MagickFormat.WebP, "lossless", "true");
        }
        else
        {
            image.Settings.SetDefine(MagickFormat.WebP, "lossless", "false");
            image.Settings.SetDefine(MagickFormat.WebP, "auto-filter", "true");
        }
    }

    private string ReserveOutputPath(
        ConversionInput input,
        ConversionOptions options,
        HashSet<string> reservedOutputs)
    {
        string sourceDir = Path.GetDirectoryName(input.SourcePath) ?? string.Empty;
        string targetDir;

        if (options.OutputMode == OutputLocationMode.CustomFolder &&
            !string.IsNullOrWhiteSpace(options.CustomOutputFolder))
        {
            targetDir = Path.GetFullPath(options.CustomOutputFolder);

            if (options.PreserveSubfolders &&
                !string.IsNullOrWhiteSpace(input.SourceRootFolder))
            {
                string rootFull = Path.GetFullPath(input.SourceRootFolder);
                string relativeDir = Path.GetRelativePath(rootFull, sourceDir);
                if (!string.IsNullOrEmpty(relativeDir) &&
                    relativeDir != "." &&
                    !relativeDir.StartsWith("..", StringComparison.Ordinal))
                {
                    targetDir = Path.Combine(targetDir, relativeDir);
                }
            }
        }
        else
        {
            targetDir = sourceDir;
        }

        string baseName = Path.GetFileNameWithoutExtension(input.SourcePath);
        if (string.IsNullOrWhiteSpace(baseName))
            baseName = "image";

        lock (_pathLock)
        {
            string candidate = Path.Combine(targetDir, $"{baseName}.webp");

            if (options.OverwriteExisting && reservedOutputs.Add(candidate))
            {
                return candidate;
            }

            if (!options.OverwriteExisting && !File.Exists(candidate) && reservedOutputs.Add(candidate))
            {
                return candidate;
            }

            int suffix = 1;
            while (true)
            {
                string next = Path.Combine(targetDir, $"{baseName} ({suffix}).webp");
                if (!File.Exists(next) && reservedOutputs.Add(next))
                {
                    return next;
                }
                suffix++;
            }
        }
    }

    private static long GetFileLengthSafe(string path)
    {
        try
        {
            return File.Exists(path) ? new FileInfo(path).Length : 0;
        }
        catch
        {
            return 0;
        }
    }

    private static void CleanupTempFile(string? tempPath)
    {
        if (string.IsNullOrWhiteSpace(tempPath))
            return;

        try
        {
            if (File.Exists(tempPath))
                File.Delete(tempPath);
        }
        catch
        {
            // Best-effort cleanup
        }
    }

    private static string SimplifyErrorMessage(Exception ex)
    {
        if (ex is MagickException)
        {
            return $"No se pudo procesar la imagen: {ex.Message}";
        }

        return ex.Message;
    }
}
