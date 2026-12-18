using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Threading;
using CaloConverter.Core.Models;
using CaloConverter.Core.Services;
using CaloConverter.Models;
using Microsoft.Win32;

namespace CaloConverter.ViewModels;

public sealed class MainViewModel : INotifyPropertyChanged
{
    private readonly WebPConversionService _conversionService = new();
    private readonly Dispatcher _dispatcher;
    private readonly HashSet<string> _queuedPaths = new(StringComparer.OrdinalIgnoreCase);

    private CancellationTokenSource? _cts;

    private int _quality = 80;
    private bool _lossless;
    private bool _useCustomOutputFolder;
    private string _customOutputFolder = string.Empty;
    private bool _preserveSubfolders = true;
    private bool _resizeEnabled;
    private string _maxWidthText = "1920";
    private string _maxHeightText = "1080";
    private bool _stripMetadata = true;
    private bool _overwriteExisting;
    private bool _deleteOriginals;

    private bool _isConverting;
    private bool _isScanning;
    private bool _isDragOver;
    private double _progressPercent;
    private string _statusText = "Arrastrá imágenes o carpetas para comenzar";
    private string? _lastOutputFolder;

    public MainViewModel()
    {
        _dispatcher = Application.Current?.Dispatcher ?? Dispatcher.CurrentDispatcher;

        Items = new ObservableCollection<QueueFileItem>();
        Items.CollectionChanged += (_, _) =>
        {
            OnPropertyChanged(nameof(ItemCount));
            OnPropertyChanged(nameof(QueueCountLabel));
            OnPropertyChanged(nameof(HasItems));
            RefreshCommandStates();
        };

        AddFilesCommand = new RelayCommand(AddFiles, () => !IsConverting);
        AddFolderCommand = new RelayCommand(AddFolder, () => !IsConverting);
        ChooseOutputFolderCommand = new RelayCommand(ChooseOutputFolder, () => !IsConverting);
        ClearQueueCommand = new RelayCommand(ClearQueue, () => !IsConverting && Items.Count > 0);
        RemoveItemCommand = new RelayCommand<QueueFileItem>(RemoveItem, item => !IsConverting && item is not null);
        StartOrCancelCommand = new RelayCommand(StartOrCancel, () => IsConverting || (Items.Count > 0 && !IsScanning));
        OpenOutputFolderCommand = new RelayCommand(OpenOutputFolder, () => HasLastOutputFolder);
    }

    public ObservableCollection<QueueFileItem> Items { get; }

    public int ItemCount => Items.Count;
    public bool HasItems => Items.Count > 0;
    public string QueueCountLabel => Items.Count == 1 ? "1 archivo" : $"{Items.Count} archivos";

    public int Quality
    {
        get => _quality;
        set
        {
            int clamped = Math.Clamp(value, 1, 100);
            if (_quality == clamped) return;
            _quality = clamped;
            OnPropertyChanged();
            OnPropertyChanged(nameof(QualityBadge));
        }
    }

    public bool Lossless
    {
        get => _lossless;
        set
        {
            if (_lossless == value) return;
            _lossless = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(IsQualitySliderEnabled));
            OnPropertyChanged(nameof(QualityBadge));
        }
    }

    public bool IsQualitySliderEnabled => !Lossless && !IsConverting;
    public string QualityBadge => Lossless ? "Sin pérdida" : $"{Quality}%";

    public bool UseSameFolder
    {
        get => !_useCustomOutputFolder;
        set
        {
            if (value && _useCustomOutputFolder)
            {
                UseCustomOutputFolder = false;
            }
        }
    }

    public bool UseCustomOutputFolder
    {
        get => _useCustomOutputFolder;
        set
        {
            if (_useCustomOutputFolder == value) return;
            _useCustomOutputFolder = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(UseSameFolder));
        }
    }

    public string CustomOutputFolder
    {
        get => _customOutputFolder;
        set
        {
            if (_customOutputFolder == value) return;
            _customOutputFolder = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(CustomOutputFolderDisplay));
        }
    }

    public string CustomOutputFolderDisplay =>
        string.IsNullOrWhiteSpace(CustomOutputFolder)
            ? "Elegir carpeta de destino..."
            : CustomOutputFolder;

    public bool PreserveSubfolders
    {
        get => _preserveSubfolders;
        set => SetField(ref _preserveSubfolders, value);
    }

    public bool ResizeEnabled
    {
        get => _resizeEnabled;
        set => SetField(ref _resizeEnabled, value);
    }

    public string MaxWidthText
    {
        get => _maxWidthText;
        set => SetField(ref _maxWidthText, value);
    }

    public string MaxHeightText
    {
        get => _maxHeightText;
        set => SetField(ref _maxHeightText, value);
    }

    public bool StripMetadata
    {
        get => _stripMetadata;
        set => SetField(ref _stripMetadata, value);
    }

    public bool OverwriteExisting
    {
        get => _overwriteExisting;
        set => SetField(ref _overwriteExisting, value);
    }

    public bool DeleteOriginals
    {
        get => _deleteOriginals;
        set => SetField(ref _deleteOriginals, value);
    }

    public bool IsConverting
    {
        get => _isConverting;
        private set
        {
            if (_isConverting == value) return;
            _isConverting = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(IsIdle));
            OnPropertyChanged(nameof(IsQualitySliderEnabled));
            OnPropertyChanged(nameof(PrimaryActionText));
            RefreshCommandStates();
        }
    }

    public bool IsIdle => !IsConverting;

    public bool IsScanning
    {
        get => _isScanning;
        private set
        {
            if (_isScanning == value) return;
            _isScanning = value;
            OnPropertyChanged();
            RefreshCommandStates();
        }
    }

    public bool IsDragOver
    {
        get => _isDragOver;
        set => SetField(ref _isDragOver, value);
    }

    public double ProgressPercent
    {
        get => _progressPercent;
        private set => SetField(ref _progressPercent, value);
    }

    public string StatusText
    {
        get => _statusText;
        private set => SetField(ref _statusText, value);
    }

    public string PrimaryActionText => IsConverting ? "Cancelar" : "Convertir a WebP";

    public string? LastOutputFolder
    {
        get => _lastOutputFolder;
        private set
        {
            if (_lastOutputFolder == value) return;
            _lastOutputFolder = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(HasLastOutputFolder));
            OpenOutputFolderCommand.RaiseCanExecuteChanged();
        }
    }

    public bool HasLastOutputFolder =>
        !string.IsNullOrWhiteSpace(LastOutputFolder) && Directory.Exists(LastOutputFolder);

    public RelayCommand AddFilesCommand { get; }
    public RelayCommand AddFolderCommand { get; }
    public RelayCommand ChooseOutputFolderCommand { get; }
    public RelayCommand ClearQueueCommand { get; }
    public RelayCommand<QueueFileItem> RemoveItemCommand { get; }
    public RelayCommand StartOrCancelCommand { get; }
    public RelayCommand OpenOutputFolderCommand { get; }

    public async Task AddPathsAsync(IEnumerable<string> paths)
    {
        if (IsConverting)
            return;

        var pathList = paths.Where(p => !string.IsNullOrWhiteSpace(p)).ToList();
        if (pathList.Count == 0)
            return;

        IsScanning = true;
        StatusText = "Buscando imágenes...";

        try
        {
            var discovery = await Task.Run(() => FileDiscoveryService.Discover(pathList));
            int added = 0;

            foreach (var input in discovery.Items)
            {
                if (_queuedPaths.Add(input.SourcePath))
                {
                    long bytes = 0;
                    try
                    {
                        bytes = new FileInfo(input.SourcePath).Length;
                    }
                    catch
                    {
                        // Ignore unreadable metadata
                    }

                    Items.Add(new QueueFileItem(input.SourcePath, input.SourceRootFolder, bytes));
                    added++;
                }
            }

            if (added > 0)
            {
                string skippedNote = discovery.SkippedCount > 0
                    ? $" ({discovery.SkippedCount} no soportados omitidos)"
                    : string.Empty;
                StatusText = $"Cola lista · {QueueCountLabel}{skippedNote}";
            }
            else if (discovery.SkippedCount > 0)
            {
                StatusText = "No se encontraron formatos de imagen soportados en la selección";
            }
            else if (Items.Count > 0)
            {
                StatusText = $"Esos archivos ya estaban en la cola · {QueueCountLabel}";
            }
            else
            {
                StatusText = "No se encontraron imágenes en la carpeta seleccionada";
            }
        }
        finally
        {
            IsScanning = false;
        }
    }

    private void AddFiles()
    {
        var dialog = new OpenFileDialog
        {
            Title = "Seleccionar imágenes para convertir a WebP",
            Multiselect = true,
            Filter = SupportedFormats.BuildOpenFileDialogFilter()
        };

        if (dialog.ShowDialog() == true && dialog.FileNames.Length > 0)
        {
            _ = AddPathsAsync(dialog.FileNames);
        }
    }

    private void AddFolder()
    {
        var dialog = new OpenFolderDialog
        {
            Title = "Seleccionar carpeta con imágenes",
            Multiselect = true
        };

        if (dialog.ShowDialog() == true)
        {
            var folders = dialog.FolderNames.Length > 0
                ? dialog.FolderNames
                : (!string.IsNullOrWhiteSpace(dialog.FolderName) ? [dialog.FolderName] : Array.Empty<string>());

            if (folders.Length > 0)
            {
                _ = AddPathsAsync(folders);
            }
        }
    }

    private void ChooseOutputFolder()
    {
        var dialog = new OpenFolderDialog
        {
            Title = "Elegir carpeta de salida para los archivos WebP",
            Multiselect = false
        };

        if (dialog.ShowDialog() == true && !string.IsNullOrWhiteSpace(dialog.FolderName))
        {
            CustomOutputFolder = dialog.FolderName;
            UseCustomOutputFolder = true;
        }
    }

    private void ClearQueue()
    {
        if (IsConverting)
            return;

        Items.Clear();
        _queuedPaths.Clear();
        ProgressPercent = 0;
        LastOutputFolder = null;
        StatusText = "Arrastrá imágenes o carpetas para comenzar";
    }

    private void RemoveItem(QueueFileItem? item)
    {
        if (IsConverting || item is null)
            return;

        if (Items.Remove(item))
        {
            _queuedPaths.Remove(item.SourcePath);
            if (Items.Count == 0)
            {
                ProgressPercent = 0;
                StatusText = "Arrastrá imágenes o carpetas para comenzar";
            }
            else
            {
                StatusText = $"Cola lista · {QueueCountLabel}";
            }
        }
    }

    private void StartOrCancel()
    {
        if (IsConverting)
        {
            _cts?.Cancel();
            StatusText = "Cancelando conversión...";
            return;
        }

        _ = ConvertAllAsync();
    }

    private async Task ConvertAllAsync()
    {
        if (Items.Count == 0)
            return;

        if (UseCustomOutputFolder && string.IsNullOrWhiteSpace(CustomOutputFolder))
        {
            ChooseOutputFolder();
            if (string.IsNullOrWhiteSpace(CustomOutputFolder))
            {
                StatusText = "Elegí una carpeta de salida o seleccioná 'Misma carpeta'";
                return;
            }
        }

        int? maxWidth = ParsePositiveInt(MaxWidthText);
        int? maxHeight = ParsePositiveInt(MaxHeightText);
        if (ResizeEnabled && maxWidth is null && maxHeight is null)
        {
            StatusText = "Indicá al menos un ancho o alto máximo válido para redimensionar";
            return;
        }

        // If every item is already completed, reset all to allow re-converting with new settings
        var targets = Items.Where(i => i.Status != ConversionStatus.Completed).ToList();
        if (targets.Count == 0)
        {
            foreach (var item in Items)
            {
                item.ResetToPending();
            }
            targets = Items.ToList();
        }
        else
        {
            foreach (var item in targets)
            {
                item.ResetToPending();
            }
        }

        var itemByPath = targets.ToDictionary(i => i.SourcePath, StringComparer.OrdinalIgnoreCase);
        var inputs = targets.Select(i => new ConversionInput(i.SourcePath, i.SourceRootFolder)).ToList();

        var options = new ConversionOptions
        {
            Quality = Quality,
            Lossless = Lossless,
            OutputMode = UseCustomOutputFolder ? OutputLocationMode.CustomFolder : OutputLocationMode.SameAsSource,
            CustomOutputFolder = UseCustomOutputFolder ? CustomOutputFolder : null,
            PreserveSubfolders = PreserveSubfolders,
            ResizeEnabled = ResizeEnabled,
            MaxWidth = maxWidth,
            MaxHeight = maxHeight,
            StripMetadata = StripMetadata,
            OverwriteExisting = OverwriteExisting,
            DeleteOriginals = DeleteOriginals
        };

        _cts = new CancellationTokenSource();
        IsConverting = true;
        ProgressPercent = 0;
        StatusText = $"Convirtiendo 0 de {inputs.Count}...";

        int completedSoFar = 0;
        int total = inputs.Count;

        try
        {
            var results = await _conversionService.ConvertBatchAsync(
                inputs,
                options,
                onItemStarted: input =>
                {
                    if (itemByPath.TryGetValue(input.SourcePath, out var row))
                    {
                        _dispatcher.BeginInvoke(() => row.Status = ConversionStatus.Converting);
                    }
                },
                onItemCompleted: result =>
                {
                    int done = Interlocked.Increment(ref completedSoFar);
                    double pct = total > 0 ? (double)done / total * 100.0 : 100.0;

                    _dispatcher.BeginInvoke(() =>
                    {
                        if (itemByPath.TryGetValue(result.SourcePath, out var row))
                        {
                            row.ApplyResult(result);
                        }

                        ProgressPercent = pct;
                        if (IsConverting)
                        {
                            StatusText = $"Convirtiendo {done} de {total}...";
                        }
                    });
                },
                cancellationToken: _cts.Token);

            UpdateFinalSummary(results, options);
        }
        finally
        {
            _cts?.Dispose();
            _cts = null;
            IsConverting = false;
        }
    }

    private void UpdateFinalSummary(IReadOnlyList<ConversionItemResult> results, ConversionOptions options)
    {
        int ok = results.Count(r => r.Status == ConversionStatus.Completed);
        int failed = results.Count(r => r.Status == ConversionStatus.Failed);
        int canceled = results.Count(r => r.Status == ConversionStatus.Canceled);

        long totalOriginal = results.Where(r => r.Status == ConversionStatus.Completed).Sum(r => r.OriginalBytes);
        long totalOutput = results.Where(r => r.Status == ConversionStatus.Completed).Sum(r => r.OutputBytes);
        long saved = totalOriginal - totalOutput;

        if (ok > 0)
        {
            var firstOut = results.FirstOrDefault(r => r.Status == ConversionStatus.Completed && !string.IsNullOrWhiteSpace(r.OutputPath))?.OutputPath;
            LastOutputFolder = options.OutputMode == OutputLocationMode.CustomFolder && !string.IsNullOrWhiteSpace(options.CustomOutputFolder)
                ? options.CustomOutputFolder
                : (!string.IsNullOrWhiteSpace(firstOut) ? Path.GetDirectoryName(firstOut) : null);
        }

        string savingsPart = string.Empty;
        if (ok > 0 && totalOriginal > 0)
        {
            double pct = (double)saved / totalOriginal * 100.0;
            savingsPart = saved >= 0
                ? $" · {ByteSizeFormatter.Format(saved)} ahorrados (-{pct:0.#}%)"
                : $" · +{ByteSizeFormatter.Format(Math.Abs(saved))}";
        }

        if (canceled > 0)
        {
            StatusText = $"Cancelado · {ok} convertidas, {canceled} canceladas";
        }
        else if (failed > 0)
        {
            StatusText = $"{ok} convertidas, {failed} con error{savingsPart}";
        }
        else
        {
            ProgressPercent = 100;
            string word = ok == 1 ? "imagen convertida" : "imágenes convertidas";
            StatusText = $"{ok} {word}{savingsPart}";
        }
    }

    private void OpenOutputFolder()
    {
        if (!HasLastOutputFolder)
            return;

        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = "explorer.exe",
                Arguments = $"\"{LastOutputFolder}\"",
                UseShellExecute = true
            });
        }
        catch
        {
            // Ignore shell launch errors
        }
    }

    private static int? ParsePositiveInt(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return null;

        return int.TryParse(raw.Trim(), out int value) && value > 0 ? value : null;
    }

    private void RefreshCommandStates()
    {
        AddFilesCommand.RaiseCanExecuteChanged();
        AddFolderCommand.RaiseCanExecuteChanged();
        ChooseOutputFolderCommand.RaiseCanExecuteChanged();
        ClearQueueCommand.RaiseCanExecuteChanged();
        RemoveItemCommand.RaiseCanExecuteChanged();
        StartOrCancelCommand.RaiseCanExecuteChanged();
        OpenOutputFolderCommand.RaiseCanExecuteChanged();
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));

    private bool SetField<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
            return false;
        field = value;
        OnPropertyChanged(propertyName);
        return true;
    }
}
