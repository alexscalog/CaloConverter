using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using CaloConverter.Helpers;
using CaloConverter.ViewModels;

namespace CaloConverter;

public partial class MainWindow : Window
{
    private readonly MainViewModel _viewModel;
    private readonly string[] _initialPaths;

    public MainWindow(string[]? initialPaths = null)
    {
        InitializeComponent();

        TryLoadWindowIcon();

        _viewModel = new MainViewModel();
        _initialPaths = initialPaths ?? Array.Empty<string>();
        DataContext = _viewModel;

        SourceInitialized += (_, _) => WindowVisualHelper.ApplyModernWindowChrome(this);
        StateChanged += MainWindow_StateChanged;
        Loaded += MainWindow_Loaded;
    }

    private void TryLoadWindowIcon()
    {
        try
        {
            Icon = BitmapFrame.Create(new Uri("pack://application:,,,/Assets/CaloConverter.ico", UriKind.Absolute));
        }
        catch
        {
            // Keep default executable icon if resource decoding fails
        }
    }

    private async void MainWindow_Loaded(object sender, RoutedEventArgs e)
    {
        if (_initialPaths.Length > 0)
        {
            await _viewModel.AddPathsAsync(_initialPaths);
        }
    }

    private void MainWindow_StateChanged(object? sender, EventArgs e)
    {
        if (WindowState == WindowState.Maximized)
        {
            RootBorder.Padding = new Thickness(7);
            RootBorder.BorderThickness = new Thickness(0);
            MaxRestoreIcon.Data = Geometry.Parse("M 0.5,2.5 L 7.5,2.5 L 7.5,9.5 L 0.5,9.5 Z M 2.5,2.5 L 2.5,0.5 L 9.5,0.5 L 9.5,7.5 L 7.5,7.5");
        }
        else
        {
            RootBorder.Padding = new Thickness(0);
            RootBorder.BorderThickness = new Thickness(1);
            MaxRestoreIcon.Data = Geometry.Parse("M 0.5,0.5 L 9.5,0.5 L 9.5,9.5 L 0.5,9.5 Z");
        }
    }

    private void Minimize_Click(object sender, RoutedEventArgs e) =>
        WindowState = WindowState.Minimized;

    private void MaximizeRestore_Click(object sender, RoutedEventArgs e) =>
        WindowState = WindowState == WindowState.Maximized
            ? WindowState.Normal
            : WindowState.Maximized;

    private void Close_Click(object sender, RoutedEventArgs e) => Close();

    private void Window_DragEnter(object sender, DragEventArgs e)
    {
        if (_viewModel.IsIdle && e.Data.GetDataPresent(DataFormats.FileDrop))
        {
            e.Effects = DragDropEffects.Copy;
            _viewModel.IsDragOver = true;
        }
        else
        {
            e.Effects = DragDropEffects.None;
        }
        e.Handled = true;
    }

    private void Window_DragOver(object sender, DragEventArgs e)
    {
        if (_viewModel.IsIdle && e.Data.GetDataPresent(DataFormats.FileDrop))
        {
            e.Effects = DragDropEffects.Copy;
            _viewModel.IsDragOver = true;
        }
        else
        {
            e.Effects = DragDropEffects.None;
        }
        e.Handled = true;
    }

    private void Window_DragLeave(object sender, DragEventArgs e)
    {
        var pos = e.GetPosition(this);
        if (pos.X <= 0 || pos.Y <= 0 || pos.X >= ActualWidth || pos.Y >= ActualHeight)
        {
            _viewModel.IsDragOver = false;
        }
    }

    private void Window_Drop(object sender, DragEventArgs e)
    {
        _viewModel.IsDragOver = false;

        if (!_viewModel.IsIdle || !e.Data.GetDataPresent(DataFormats.FileDrop))
            return;

        if (e.Data.GetData(DataFormats.FileDrop) is string[] dropped && dropped.Length > 0)
        {
            _ = _viewModel.AddPathsAsync(dropped);
        }
        e.Handled = true;
    }

    private void NumericTextBox_PreviewTextInput(object sender, TextCompositionEventArgs e)
    {
        e.Handled = !e.Text.All(char.IsDigit);
    }
}
