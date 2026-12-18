namespace CaloConverter.Core.Models;

public static class SupportedFormats
{
    public static readonly IReadOnlySet<string> Extensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        // Standard web & desktop
        ".jpg", ".jpeg", ".jpe", ".jfif",
        ".png", ".apng",
        ".bmp", ".dib",
        ".gif",
        ".tif", ".tiff",
        ".ico", ".cur",
        ".webp",

        // Modern & mobile formats
        ".heic", ".heif", ".hif",
        ".avif",
        ".jxl",
        ".jp2", ".j2k", ".jpf", ".jpx",

        // Vector, design & raster
        ".svg", ".svgz",
        ".psd", ".psb",
        ".tga", ".icb", ".vda", ".vst",
        ".pcx",
        ".dds",
        ".exr", ".hdr",
        ".ppm", ".pgm", ".pbm", ".pnm",
        ".xbm", ".xpm",
        ".qoi",

        // Camera RAW
        ".dng", ".cr2", ".cr3", ".nef", ".arw",
        ".orf", ".rw2", ".raf", ".pef", ".srw",
        ".rwl", ".iiq", ".3fr", ".erf", ".kdc",
        ".mef", ".mrw", ".nrw", ".srf", ".sr2", ".x3f"
    };

    public static bool IsSupported(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath))
            return false;

        var ext = Path.GetExtension(filePath);
        return !string.IsNullOrEmpty(ext) && Extensions.Contains(ext);
    }

    public static string BuildOpenFileDialogFilter()
    {
        var patterns = string.Join(";", Extensions.OrderBy(e => e).Select(e => $"*{e}"));
        return $"Todas las imágenes soportadas|{patterns}|Todos los archivos (*.*)|*.*";
    }
}
