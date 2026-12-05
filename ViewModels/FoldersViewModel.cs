using System;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TuneVault.Models;

namespace TuneVault.ViewModels;

public sealed partial class FoldersViewModel : ObservableObject
{
    private static readonly StringComparer FolderComparer =
        OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;

    private readonly LibraryViewModel _library;

    public FoldersViewModel(LibraryViewModel library)
    {
        _library = library;
        Folders = new ObservableCollection<FolderSummary>();
        FolderSongs = new ObservableCollection<Track>();
        Folders.CollectionChanged += (_, _) => OnPropertyChanged(nameof(ShowFoldersNoResults));
        FolderSongs.CollectionChanged += (_, _) => OnPropertyChanged(nameof(ShowFolderSongsNoResults));
        _library.PropertyChanged += OnLibraryPropertyChanged;
    }

    public ObservableCollection<FolderSummary> Folders { get; }
    public ObservableCollection<Track> FolderSongs { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsFolderDetailView))]
    [NotifyPropertyChangedFor(nameof(ShowFoldersList))]
    [NotifyPropertyChangedFor(nameof(ShowFoldersNoResults))]
    [NotifyPropertyChangedFor(nameof(ShowFolderSongsNoResults))]
    private FolderSummary? _selectedFolder;

    public bool IsFolderDetailView => SelectedFolder is not null;
    public bool ShowFoldersList => SelectedFolder is null;

    /// <summary>No folder matches the current global search; not shown inside folder detail.</summary>
    public bool ShowFoldersNoResults => _library.IsSearchActive && !IsFolderDetailView && Folders.Count == 0;

    /// <summary>Inside a folder, no song matches the current global search.</summary>
    public bool ShowFolderSongsNoResults => _library.IsSearchActive && IsFolderDetailView && FolderSongs.Count == 0;

    partial void OnSelectedFolderChanged(FolderSummary? value)
    {
        if (value is null)
        {
            FolderSongs.Clear();
        }
        else
        {
            RefreshFolderSongs();
        }
    }

    [RelayCommand]
    public void BackToFolders()
    {
        SelectedFolder = null;
    }

    private void OnLibraryPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(LibraryViewModel.SearchText)) return;
        RefreshFolders();
        RefreshFolderSongs();
        OnPropertyChanged(nameof(ShowFoldersNoResults));
        OnPropertyChanged(nameof(ShowFolderSongsNoResults));
    }

    public void RefreshFolders()
    {
        var term = _library.SearchText;
        var folders = _library.AllTracks
            .GroupBy(FolderKey, FolderComparer)
            .Select(g =>
            {
                var name = Path.GetFileName(g.Key);
                return new FolderSummary(
                    string.IsNullOrEmpty(name) ? g.Key : name,
                    g.Key,
                    g.Count());
            })
            .Where(f => string.IsNullOrWhiteSpace(term)
                        || f.Name.Contains(term.Trim(), StringComparison.OrdinalIgnoreCase))
            .OrderBy(f => f.Name, FolderComparer)
            .ToList();

        Folders.Clear();
        foreach (var f in folders)
        {
            Folders.Add(f);
        }
    }

    public void RefreshFolderSongs()
    {
        if (SelectedFolder is null) return;

        var filtered = _library.AllTracks
            .Where(t => FolderComparer.Equals(FolderKey(t), SelectedFolder.Path))
            .Where(t => LibraryViewModel.MatchesSearch(t, _library.SearchText));

        FolderSongs.Clear();
        foreach (var t in filtered)
        {
            FolderSongs.Add(t);
        }
    }

    private static string FolderKey(Track track) =>
        Path.GetDirectoryName(track.FilePath) ?? "Unknown Folder";
}
