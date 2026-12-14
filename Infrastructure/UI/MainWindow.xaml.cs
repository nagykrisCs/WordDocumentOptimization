using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace WordOptimization.Infrastructure.UI;

/// <summary>The view: only window plumbing (drag &amp; drop, focus, closing). The flow is in <see cref="MainViewModel"/>.</summary>
public partial class MainWindow : Window
{
    private readonly MainViewModel _viewModel;
    private bool _closeConfirmed;

    public MainWindow(MainViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        DataContext = viewModel;
        viewModel.PropertyChanged += OnViewModelPropertyChanged;
        viewModel.CloseRequested += (_, _) => { _closeConfirmed = true; Close(); };
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        // After the window is visible, so the one-time question appears on top of it.
        Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, () =>
        {
            _viewModel.Initialize();
            FocusFor(_viewModel.Screen);
        });
    }

    private void OnPreviewDragOver(object sender, DragEventArgs e)
    {
        e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) && _viewModel.CanAcceptFiles
            ? DragDropEffects.Copy
            : DragDropEffects.None;
        e.Handled = true;
    }

    private void OnPreviewDrop(object sender, DragEventArgs e)
    {
        e.Handled = true;
        if (e.Data.GetData(DataFormats.FileDrop) is string[] files)
        {
            _viewModel.LoadFiles(files);
            Activate();
            FocusFor(_viewModel.Screen);
        }
    }

    private void OnClosing(object? sender, CancelEventArgs e)
    {
        if (!_closeConfirmed && !_viewModel.TryClose())
            e.Cancel = true; // the job is cancelled first; the window closes when Word is done
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(MainViewModel.Screen) or nameof(MainViewModel.HasFile))
            Dispatcher.BeginInvoke(DispatcherPriority.Input, () => FocusFor(_viewModel.Screen));
    }

    /// <summary>Puts the keyboard focus on the most likely next action of each screen.</summary>
    private void FocusFor(AppScreen screen)
    {
        Control target = screen switch
        {
            AppScreen.Main => _viewModel.HasFile ? StartButton : BrowseButton,
            AppScreen.Working => CancelButton,
            AppScreen.Result => _viewModel.IsSingleResult ? OpenFileButton : OpenFolderButton,
            AppScreen.Error => _viewModel.CanRetry ? RetryButton : OtherFileButton,
            _ => HelpButton
        };
        target.Focus();
    }
}
