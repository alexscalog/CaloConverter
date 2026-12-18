using System.ComponentModel;
using System.IO;
using System.Runtime.CompilerServices;
using CaloConverter.Core.Models;

namespace CaloConverter.Models;

public sealed class QueueFileItem : INotifyPropertyChanged
{
    private ConversionStatus _status = ConversionStatus.Pending;
    private long _outputBytes;
    private string? _outputPath;
    private string? _errorMessage;

    public QueueFileItem(string sourcePath, string? sourceRootFolder, long originalBytes)
    {
        SourcePath = sourcePath;
        SourceRootFolder = sourceRootFolder;
        OriginalBytes = originalBytes;
        FileName = Path.GetFileName(sourcePath);
        DirectoryName = Path.GetDirectoryName(sourcePath) ?? string.Empty;

        var ext = Path.GetExtension(sourcePath).TrimStart('.').ToUpperInvariant();
        FormatBadge = string.IsNullOrEmpty(ext) ? "IMG" : ext;
    }

    public string SourcePath { get; }
    public string? SourceRootFolder { get; }
    public string FileName { get; }
    public string DirectoryName { get; }
    public string FormatBadge { get; }
    public long OriginalBytes { get; }

    public ConversionStatus Status
    {
        get => _status;
        set
        {
            if (_status == value) return;
            _status = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(StatusLabel));
            OnPropertyChanged(nameof(SizeSummary));
            OnPropertyChanged(nameof(TooltipDetails));
        }
    }

    public long OutputBytes
    {
        get => _outputBytes;
        set
        {
            if (_outputBytes == value) return;
            _outputBytes = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(SizeSummary));
            OnPropertyChanged(nameof(StatusLabel));
        }
    }

    public string? OutputPath
    {
        get => _outputPath;
        set
        {
            if (_outputPath == value) return;
            _outputPath = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(TooltipDetails));
        }
    }

    public string? ErrorMessage
    {
        get => _errorMessage;
        set
        {
            if (_errorMessage == value) return;
            _errorMessage = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(TooltipDetails));
        }
    }

    public string SizeSummary
    {
        get
        {
            if (Status == ConversionStatus.Completed && OutputBytes > 0)
            {
                return $"{ByteSizeFormatter.Format(OriginalBytes)}  →  {ByteSizeFormatter.Format(OutputBytes)}";
            }

            return OriginalBytes > 0
                ? $"{ByteSizeFormatter.Format(OriginalBytes)}  ·  {ShortFolderLabel}"
                : ShortFolderLabel;
        }
    }

    public string StatusLabel
    {
        get
        {
            return Status switch
            {
                ConversionStatus.Pending => "Pendiente",
                ConversionStatus.Converting => "Convirtiendo…",
                ConversionStatus.Completed => FormatSavingsLabel(),
                ConversionStatus.Failed => "Error",
                ConversionStatus.Canceled => "Cancelado",
                _ => "Pendiente"
            };
        }
    }

    public string TooltipDetails
    {
        get
        {
            if (Status == ConversionStatus.Failed && !string.IsNullOrWhiteSpace(ErrorMessage))
                return $"{SourcePath}\nError: {ErrorMessage}";

            if (Status == ConversionStatus.Completed && !string.IsNullOrWhiteSpace(OutputPath))
                return $"Origen: {SourcePath}\nDestino: {OutputPath}";

            return SourcePath;
        }
    }

    private string ShortFolderLabel
    {
        get
        {
            if (string.IsNullOrWhiteSpace(DirectoryName))
                return string.Empty;

            var name = Path.GetFileName(DirectoryName.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
            return string.IsNullOrWhiteSpace(name) ? DirectoryName : name;
        }
    }

    private string FormatSavingsLabel()
    {
        if (OriginalBytes <= 0 || OutputBytes <= 0)
            return "Listo";

        double pct = (double)(OriginalBytes - OutputBytes) / OriginalBytes * 100.0;
        if (pct >= 0.5)
            return $"-{pct:0}%";
        if (pct <= -0.5)
            return $"+{Math.Abs(pct):0}%";

        return "Listo";
    }

    public void ResetToPending()
    {
        ErrorMessage = null;
        OutputPath = null;
        OutputBytes = 0;
        Status = ConversionStatus.Pending;
    }

    public void ApplyResult(ConversionItemResult result)
    {
        OutputPath = result.OutputPath;
        OutputBytes = result.OutputBytes;
        ErrorMessage = result.ErrorMessage;
        Status = result.Status;
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
