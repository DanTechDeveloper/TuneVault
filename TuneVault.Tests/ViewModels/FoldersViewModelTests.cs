using Avalonia.Headless.XUnit;
using System;
using System.IO;
using System.Linq;
using TuneVault.Models;
using TuneVault.Services;
using TuneVault.ViewModels;
using Xunit;

namespace TuneVault.Tests.ViewModels;

public class FoldersViewModelTests
{
    private static (FoldersViewModel folders, string dbPath) CreateFolders()
    {
        var dbPath = Path.Combine(Path.GetTempPath(), $"tunevault-folders-{Guid.NewGuid()}.db");
        var repo = new SqliteLibraryRepository(dbPath);
        repo.InitializeAsync().GetAwaiter().GetResult();

        var root = Path.Combine(Path.GetTempPath(), $"tunevault-folders-{Guid.NewGuid()}");
        var albumA = Path.Combine(root, "AlbumA");
        var albumB = Path.Combine(root, "AlbumB");

        repo.AddRangeAsync(new[]
        {
            new Track { FilePath = Path.Combine(albumA, "01.mp3"), Title = "A1", Artist = "X", Duration = TimeSpan.FromSeconds(10) },
            new Track { FilePath = Path.Combine(albumA, "02.mp3"), Title = "A2", Artist = "X", Duration = TimeSpan.FromSeconds(10) },
            new Track { FilePath = Path.Combine(albumB, "03.mp3"), Title = "B1", Artist = "Y", Duration = TimeSpan.FromSeconds(10) },
        }).GetAwaiter().GetResult();

        var library = new LibraryViewModel(
            new SoundFileMetadataReader(),
            new AvaloniaFilePickerService(() => null),
            repo);
        library.LoadLibraryAsync().GetAwaiter().GetResult();

        var folders = new FoldersViewModel(library);
        folders.RefreshFolders();
        return (folders, dbPath);
    }

    private static void Cleanup(string dbPath)
    {
        try { File.Delete(dbPath); } catch { }
        try { File.Delete(dbPath + "-wal"); } catch { }
        try { File.Delete(dbPath + "-shm"); } catch { }
    }

    [AvaloniaFact]
    public void SelectingFolder_LoadsOnlyThatFoldersSongs()
    {
        var (folders, dbPath) = CreateFolders();
        try
        {
            Assert.Equal(2, folders.Folders.Count);

            var albumA = folders.Folders.Single(f => f.Name == "AlbumA");
            Assert.Equal(2, albumA.TrackCount);

            folders.SelectedFolder = albumA;

            Assert.True(folders.IsFolderDetailView);
            Assert.Equal(2, folders.FolderSongs.Count);
            Assert.All(folders.FolderSongs, t =>
                Assert.Equal(albumA.Path, Path.GetDirectoryName(t.FilePath)));

            var albumB = folders.Folders.Single(f => f.Name == "AlbumB");
            folders.SelectedFolder = albumB;

            Assert.Single(folders.FolderSongs);
            Assert.All(folders.FolderSongs, t =>
                Assert.Equal(albumB.Path, Path.GetDirectoryName(t.FilePath)));
        }
        finally { Cleanup(dbPath); }
    }

    [AvaloniaFact]
    public void BackToFolders_ClearsDetailState()
    {
        var (folders, dbPath) = CreateFolders();
        try
        {
            folders.SelectedFolder = folders.Folders.Single(f => f.Name == "AlbumA");
            Assert.NotEmpty(folders.FolderSongs);

            folders.BackToFolders();

            Assert.Null(folders.SelectedFolder);
            Assert.False(folders.IsFolderDetailView);
            Assert.Empty(folders.FolderSongs);
        }
        finally { Cleanup(dbPath); }
    }

    [AvaloniaFact]
    public void Search_FiltersFolderSongs_ByMatchesSearch()
    {
        var dbPath = Path.Combine(Path.GetTempPath(), $"tunevault-folders-{Guid.NewGuid()}.db");
        try
        {
            var repo = new SqliteLibraryRepository(dbPath);
            repo.InitializeAsync().GetAwaiter().GetResult();
            var root = Path.Combine(Path.GetTempPath(), $"tunevault-folders-{Guid.NewGuid()}");
            var dir = Path.Combine(root, "Nadarang");
            repo.AddRangeAsync(new[]
            {
                new Track { FilePath = Path.Combine(dir, "01.mp3"), Title = "Nadarang", Artist = "X", Duration = TimeSpan.FromSeconds(10) },
                new Track { FilePath = Path.Combine(dir, "02.mp3"), Title = "Other", Artist = "Y", Duration = TimeSpan.FromSeconds(10) },
            }).GetAwaiter().GetResult();
            var library = new LibraryViewModel(new SoundFileMetadataReader(), new AvaloniaFilePickerService(() => null), repo);
            library.LoadLibraryAsync().GetAwaiter().GetResult();
            var folders = new FoldersViewModel(library);
            folders.RefreshFolders();
            folders.SelectedFolder = folders.Folders.Single(f => f.Name == "Nadarang");
            Assert.Equal(2, folders.FolderSongs.Count);

            library.SearchText = "nadarang";
            // FoldersViewModel reacts to SearchText changes.
            Assert.Single(folders.FolderSongs);
            Assert.Equal("Nadarang", folders.FolderSongs[0].Title);

            library.SearchText = "";
            Assert.Equal(2, folders.FolderSongs.Count);
        }
        finally { Cleanup(dbPath); }
    }
}
