using System.IO;
using System.Windows;
using CaloConverter.Core.Models;
using CaloConverter.Core.Services;
using ImageMagick;

namespace CaloConverter;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        if (e.Args.Any(a => a.Equals("--self-test", StringComparison.OrdinalIgnoreCase)))
        {
            int code = RunSelfTest();
            Shutdown(code);
            return;
        }

        base.OnStartup(e);

        var initialPaths = e.Args
            .Where(a => !a.StartsWith("-", StringComparison.Ordinal) && (File.Exists(a) || Directory.Exists(a)))
            .ToArray();

        var mainWindow = new MainWindow(initialPaths);
        MainWindow = mainWindow;
        mainWindow.Show();
    }

    private static int RunSelfTest()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), $"caloconverter_selftest_{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);

        try
        {
            string inputPng = Path.Combine(tempDir, "sample.png");
            using (var src = new MagickImage(new MagickColor(139, 92, 246, 255), 128, 96))
            {
                src.Write(inputPng, MagickFormat.Png);
            }

            var service = new WebPConversionService();
            var result = service.ConvertSingle(
                new ConversionInput(inputPng),
                new ConversionOptions
                {
                    Quality = 80,
                    ResizeEnabled = true,
                    MaxWidth = 64,
                    MaxHeight = 64
                });

            if (result.Status != ConversionStatus.Completed ||
                string.IsNullOrWhiteSpace(result.OutputPath) ||
                !File.Exists(result.OutputPath))
            {
                File.WriteAllText(Path.Combine(tempDir, "error.txt"), result.ErrorMessage ?? "Conversion failed");
                return 1;
            }

            using var verify = new MagickImage(result.OutputPath);
            if (verify.Format != MagickFormat.WebP || verify.Width != 64 || verify.Height != 48)
            {
                return 2;
            }

            return 0;
        }
        catch
        {
            return 3;
        }
        finally
        {
            try
            {
                Directory.Delete(tempDir, recursive: true);
            }
            catch
            {
                // Ignore temp cleanup failures
            }
        }
    }
}
