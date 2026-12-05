using System;
using System.ComponentModel;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.VisualTree;
using TuneVault.ViewModels;

namespace TuneVault.Views;

public partial class FoldersView : UserControl
{
    private FoldersViewModel? _folders;
    private ScrollViewer? _songScroll;
    private bool _resetScrollPending;

    public FoldersView()
    {
        InitializeComponent();
        DataContextChanged += OnDataContextChanged;
        LayoutUpdated += OnLayoutUpdated;
    }

    private void OnDataContextChanged(object? sender, EventArgs e)
    {
        if (_folders is not null)
        {
            _folders.PropertyChanged -= OnFoldersPropertyChanged;
        }

        _folders = (DataContext as MainWindowViewModel)?.Folders;
        _songScroll = null;
        _resetScrollPending = false;

        if (_folders is not null)
        {
            _folders.PropertyChanged += OnFoldersPropertyChanged;
        }
    }

    private void OnFoldersPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(FoldersViewModel.SelectedFolder))
        {
            _resetScrollPending = true;
        }
    }

    private void OnLayoutUpdated(object? sender, EventArgs e)
    {
        if (!_resetScrollPending || !FolderSongsList.IsEffectivelyVisible)
        {
            return;
        }

        _songScroll ??= FolderSongsList.GetVisualDescendants().OfType<ScrollViewer>().FirstOrDefault();
        if (_songScroll is null)
        {
            return;
        }

        _resetScrollPending = false;
        // FolderSongs is repopulated while the list is hidden, so the old offset
        // and extent would blank a shorter folder and hide a longer one's bar.
        _songScroll.Offset = new Vector(0, 0);
        FolderSongsList.InvalidateMeasure();
        // Content size changed but ScrollContentPresenter's own size didn't, so its
        // arrange (and thus ScrollViewer.Extent) wouldn't otherwise rerun.
        _songScroll.GetVisualDescendants().OfType<ScrollContentPresenter>().FirstOrDefault()?.InvalidateArrange();
    }
}
