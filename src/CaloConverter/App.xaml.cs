using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using CaloConverter.Core.Models;
using CaloConverter.Core.Services;
using ImageMagick;

namespace CaloConverter;

public partial class App : Application
{
    private bool _isSelfTest;

    public App()
    {
        AppDomain.CurrentDomain.UnhandledException += OnDomainUnhandledException;
        DispatcherUnhandledException += OnDispatcherUnhandledException;
        TaskScheduler.UnobservedTaskException += OnUnobservedTaskException;
    }

    protected override void OnStartup(StartupEventArgs e)
    {
        _isSelfTest = e.Args.Any(a => a.Equals("--self-test", StringComparison.OrdinalIgnoreCase));

        base.OnStartup(e);

        if (_isSelfTest)
        {
            string? logPath = GetArgValue(e.Args, "--log");
            string? screenshotPath = GetArgValue(e.Args, "--screenshot");
            RunFullSelfTest(logPath, screenshotPath);
            return;
        }

        try
        {
            var initialPaths = e.Args
                .Where(a => !a.StartsWith("-", StringComparison.Ordinal) && (File.Exists(a) || Directory.Exists(a)))
                .ToArray();

            var mainWindow = new MainWindow(initialPaths);
            MainWindow = mainWindow;
            mainWindow.Show();
        }
        catch (Exception ex)
        {
            HandleFatalException("Error al iniciar CaloConverter", ex);
            Shutdown(1);
        }
    }

    private void RunFullSelfTest(string? logPath, string? screenshotPath)
    {
        void Log(string message)
        {
            try
            {
                if (!string.IsNullOrWhiteSpace(logPath))
                {
                    var dir = Path.GetDirectoryName(Path.GetFullPath(logPath));
                    if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                    File.AppendAllText(logPath, $"[{DateTime.UtcNow:HH:mm:ss.fff}] {message}{Environment.NewLine}");
                }
            }
            catch
            {
                // Ignore log write errors
            }
        }

        try
        {
            Log("Starting full GUI + conversion self-test...");

            // 1. Test real MainWindow creation, layout, and rendering
            var mainWindow = new MainWindow();
            MainWindow = mainWindow;
            Log("MainWindow instantiated successfully.");

            mainWindow.ContentRendered += (_, _) =>
            {
                try
                {
                    Log($"MainWindow ContentRendered: {mainWindow.ActualWidth}x{mainWindow.ActualHeight}, IsLoaded={mainWindow.IsLoaded}");

                    if (mainWindow.ActualWidth <= 0 || mainWindow.ActualHeight <= 0)
                    {
                        Log("ERROR: MainWindow rendered with zero dimensions.");
                        Shutdown(10);
                        return;
                    }

                    if (!string.IsNullOrWhiteSpace(screenshotPath))
                    {
                        CaptureWindowScreenshot(mainWindow, screenshotPath);
                        Log($"Screenshot saved to {screenshotPath}");
                    }

                    // 2. Test Magick.NET WebP conversion
                    int convCode = RunConversionSelfTest(Log);
                    if (convCode != 0)
                    {
                        Log($"ERROR: Conversion self-test failed with code {convCode}");
                        Shutdown(convCode);
                        return;
                    }

                    Log("ALL SELF-TESTS PASSED.");
                    mainWindow.Close();
                    Shutdown(0);
                }
                catch (Exception ex)
                {
                    Log($"FATAL inside ContentRendered: {ex}");
                    Shutdown(11);
                }
            };

            mainWindow.Show();
            Log("MainWindow.Show() completed.");

            // Safety timeout in case ContentRendered never fires
            var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(15) };
            timer.Tick += (_, _) =>
            {
                timer.Stop();
                Log("ERROR: Self-test timed out waiting for ContentRendered.");
                Shutdown(12);
            };
            timer.Start();
        }
        catch (Exception ex)
        {
            Log($"FATAL during MainWindow startup: {ex}");
            Shutdown(1);
        }
    }

    private static void CaptureWindowScreenshot(Window window, string outputPath)
    {
        window.UpdateLayout();
        int width = Math.Max(1, (int)Math.Ceiling(window.ActualWidth));
        int height = Math.Max(1, (int)Math.Ceiling(window.ActualHeight));

        var rtb = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
        rtb.Render(window);

        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(rtb));

        var dir = Path.GetDirectoryName(Path.GetFullPath(outputPath));
        if (!string.IsNullOrEmpty(dir))
            Directory.CreateDirectory(dir);

        using var fs = File.Create(outputPath);
        encoder.Save(fs);
    }

    private static int RunConversionSelfTest(Action<string> log)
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
                log($"Conversion failed: {result.ErrorMessage}");
                return 2;
            }

            using var verify = new MagickImage(result.OutputPath);
            if (verify.Format != MagickFormat.WebP || verify.Width != 64 || verify.Height != 48)
            {
                log($"Unexpected output: {verify.Format} {verify.Width}x{verify.Height}");
                return 3;
            }

            log($"Conversion verified: WebP {verify.Width}x{verify.Height}, {result.OutputBytes} bytes.");
            return 0;
        }
        catch (Exception ex)
        {
            log($"Conversion exception: {ex}");
            return 4;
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

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        HandleFatalException("Error inesperado en la interfaz", e.Exception);
        e.Handled = true;
        Shutdown(1);
    }

    private void OnDomainUnhandledException(object sender, UnhandledExceptionEventArgs e)
    {
        if (e.ExceptionObject is Exception ex)
        {
            HandleFatalException("Error fatal en CaloConverter", ex);
        }
    }

    private static void OnUnobservedTaskException(object? sender, UnobservedTaskExceptionEventArgs e)
    {
        WriteCrashLog("UnobservedTaskException", e.Exception);
        e.SetObserved();
    }

    private void HandleFatalException(string title, Exception ex)
    {
        string logFile = WriteCrashLog(title, ex);
        if (!_isSelfTest)
        {
            try
            {
                MessageBox.Show(
                    $"Ocurrió un error al abrir CaloConverter:\n\n{ex.Message}\n\nDetalle guardado en:\n{logFile}",
                    "CaloConverter — Error",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
            catch
            {
                // Ignore MessageBox errors if UI subsystem failed
            }
        }
    }

    private static string WriteCrashLog(string context, Exception ex)
    {
        string logDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "CaloConverter");
        string logFile = Path.Combine(logDir, "crash.log");

        try
        {
            Directory.CreateDirectory(logDir);
            File.AppendAllText(
                logFile,
                $"=== {DateTime.Now:yyyy-MM-dd HH:mm:ss} | {context} ==={Environment.NewLine}{ex}{Environment.NewLine}{Environment.NewLine}");
        }
        catch
        {
            logFile = Path.Combine(Path.GetTempPath(), "CaloConverter_crash.log");
            try
            {
                File.AppendAllText(logFile, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} | {context}{Environment.NewLine}{ex}{Environment.NewLine}");
            }
            catch
            {
                // Best effort
            }
        }

        return logFile;
    }

    private static string? GetArgValue(string[] args, string flag)
    {
        for (int i = 0; i < args.Length - 1; i++)
        {
            if (args[i].Equals(flag, StringComparison.OrdinalIgnoreCase))
                return args[i + 1];
        }
        return null;
    }
}
