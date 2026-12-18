using CaloConverter.Core.Models;
using CaloConverter.Core.Services;
using ImageMagick;
using Xunit;

namespace CaloConverter.Tests;

public sealed class WebPConversionServiceTests : IDisposable
{
    private readonly string _tempDir;
    private readonly WebPConversionService _service = new();

    public WebPConversionServiceTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), $"caloconverter_tests_{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempDir);
    }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_tempDir))
                Directory.Delete(_tempDir, recursive: true);
        }
        catch
        {
            // Ignore cleanup errors
        }
    }

    [Theory]
    [InlineData("sample.png", MagickFormat.Png)]
    [InlineData("sample.jpg", MagickFormat.Jpeg)]
    [InlineData("sample.bmp", MagickFormat.Bmp)]
    [InlineData("sample.tif", MagickFormat.Tiff)]
    [InlineData("sample.gif", MagickFormat.Gif)]
    public void ConvertsCommonFormatsToWebP(string fileName, MagickFormat format)
    {
        string inputPath = CreateSolidImage(fileName, format, 160, 120);

        var result = _service.ConvertSingle(
            new ConversionInput(inputPath),
            new ConversionOptions { Quality = 80 });

        Assert.Equal(ConversionStatus.Completed, result.Status);
        Assert.NotNull(result.OutputPath);
        Assert.True(File.Exists(result.OutputPath));
        Assert.EndsWith(".webp", result.OutputPath, StringComparison.OrdinalIgnoreCase);

        using var output = new MagickImage(result.OutputPath);
        Assert.Equal(MagickFormat.WebP, output.Format);
        Assert.Equal(160u, output.Width);
        Assert.Equal(120u, output.Height);
    }

    [Fact]
    public void LosslessPreservesExactDimensionsAndWritesWebP()
    {
        string inputPath = CreateSolidImage("transparent.png", MagickFormat.Png, 100, 80, new MagickColor(139, 92, 246, 128));

        var result = _service.ConvertSingle(
            new ConversionInput(inputPath),
            new ConversionOptions { Lossless = true });

        Assert.Equal(ConversionStatus.Completed, result.Status);
        Assert.NotNull(result.OutputPath);

        using var output = new MagickImage(result.OutputPath);
        Assert.Equal(MagickFormat.WebP, output.Format);
        Assert.True(output.HasAlpha);
        Assert.Equal(100u, output.Width);
        Assert.Equal(80u, output.Height);
    }

    [Fact]
    public void ResizeShrinksLargeImageProportionallyAndDoesNotUpscaleSmallImage()
    {
        string largePath = CreateSolidImage("large.png", MagickFormat.Png, 400, 200);
        string smallPath = CreateSolidImage("small.png", MagickFormat.Png, 60, 40);

        var options = new ConversionOptions
        {
            ResizeEnabled = true,
            MaxWidth = 100,
            MaxHeight = 100
        };

        var largeRes = _service.ConvertSingle(new ConversionInput(largePath), options);
        var smallRes = _service.ConvertSingle(new ConversionInput(smallPath), options);

        Assert.Equal(ConversionStatus.Completed, largeRes.Status);
        Assert.Equal(ConversionStatus.Completed, smallRes.Status);

        using var largeOut = new MagickImage(largeRes.OutputPath!);
        Assert.Equal(100u, largeOut.Width);
        Assert.Equal(50u, largeOut.Height);

        using var smallOut = new MagickImage(smallRes.OutputPath!);
        Assert.Equal(60u, smallOut.Width);
        Assert.Equal(40u, smallOut.Height);
    }

    [Fact]
    public async Task BatchPreservesSubfoldersAndAvoidsNameCollisions()
    {
        string root = Path.Combine(_tempDir, "input_root");
        string subA = Path.Combine(root, "subA");
        string subB = Path.Combine(root, "subB");
        Directory.CreateDirectory(subA);
        Directory.CreateDirectory(subB);

        string fileA = CreateSolidImage(Path.Combine("input_root", "subA", "photo.png"), MagickFormat.Png, 64, 64);
        string fileB = CreateSolidImage(Path.Combine("input_root", "subB", "photo.jpg"), MagickFormat.Jpeg, 64, 64);
        File.WriteAllText(Path.Combine(subA, "ignore.txt"), "not an image");

        var discovery = FileDiscoveryService.Discover([root]);
        Assert.Equal(2, discovery.Items.Count);

        string outFolder = Path.Combine(_tempDir, "out_preserve");
        var results = await _service.ConvertBatchAsync(
            discovery.Items,
            new ConversionOptions
            {
                OutputMode = OutputLocationMode.CustomFolder,
                CustomOutputFolder = outFolder,
                PreserveSubfolders = true
            });

        Assert.All(results, r => Assert.Equal(ConversionStatus.Completed, r.Status));
        Assert.True(File.Exists(Path.Combine(outFolder, "subA", "photo.webp")));
        Assert.True(File.Exists(Path.Combine(outFolder, "subB", "photo.webp")));

        // Flat output without PreserveSubfolders must auto-disambiguate collisions safely
        string flatOut = Path.Combine(_tempDir, "out_flat");
        var flatResults = await _service.ConvertBatchAsync(
            discovery.Items,
            new ConversionOptions
            {
                OutputMode = OutputLocationMode.CustomFolder,
                CustomOutputFolder = flatOut,
                PreserveSubfolders = false,
                OverwriteExisting = false
            });

        Assert.All(flatResults, r => Assert.Equal(ConversionStatus.Completed, r.Status));
        var generatedFiles = Directory.GetFiles(flatOut, "*.webp");
        Assert.Equal(2, generatedFiles.Length);
        Assert.NotEqual(fileA, fileB);
    }

    [Fact]
    public void DeleteOriginalsRemovesSourceOnlyAfterValidWebPCreated()
    {
        string inputPath = CreateSolidImage("to_delete.png", MagickFormat.Png, 80, 80);

        var result = _service.ConvertSingle(
            new ConversionInput(inputPath),
            new ConversionOptions { DeleteOriginals = true });

        Assert.Equal(ConversionStatus.Completed, result.Status);
        Assert.False(File.Exists(inputPath));
        Assert.True(File.Exists(result.OutputPath));
    }

    [Fact]
    public void AnimatedGifConvertsToMultiFrameAnimatedWebP()
    {
        string gifPath = Path.Combine(_tempDir, "anim.gif");
        using (var anim = new MagickImageCollection())
        {
            var f1 = new MagickImage(MagickColors.MediumPurple, 40, 40) { AnimationDelay = 20 };
            var f2 = new MagickImage(MagickColors.SlateGray, 40, 40) { AnimationDelay = 20 };
            anim.Add(f1);
            anim.Add(f2);
            anim.Write(gifPath, MagickFormat.Gif);
        }

        var result = _service.ConvertSingle(new ConversionInput(gifPath), new ConversionOptions { Quality = 85 });

        Assert.Equal(ConversionStatus.Completed, result.Status);
        using var outFrames = new MagickImageCollection(result.OutputPath!);
        Assert.Equal(2, outFrames.Count);
        Assert.Equal(MagickFormat.WebP, outFrames[0].Format);
    }

    private string CreateSolidImage(string relativePath, MagickFormat format, uint width, uint height, MagickColor? color = null)
    {
        string fullPath = Path.Combine(_tempDir, relativePath);
        string? dir = Path.GetDirectoryName(fullPath);
        if (!string.IsNullOrEmpty(dir))
            Directory.CreateDirectory(dir);

        using var img = new MagickImage(color ?? MagickColors.MediumPurple, width, height);
        img.Write(fullPath, format);
        return fullPath;
    }
}
