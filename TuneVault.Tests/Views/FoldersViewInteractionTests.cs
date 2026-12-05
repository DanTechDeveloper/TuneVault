using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Moq;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TuneVault.Models;
using TuneVault.Services;
using TuneVault.ViewModels;
using TuneVault.Views;
using Xunit;

namespace TuneVault.Tests.Views;

public class FoldersViewInteractionTests
{
    private static Mock<IAudioPlayer> MakePlayer()
    {
        var player = new Mock<IAudioPlayer>();
        player.Setup(p => p.Load(It.IsAny<string>())).Returns(TimeSpan.FromSeconds(100));
        player.Setup(p => p.IsPlaying).Returns(false);
        return player;
    }

    private static (MainWindowViewModel vm, FoldersView view, Window window) CreateApp(string dbPath)
    {
        var repo = new SqliteLibraryRepository(dbPath);
        repo.InitializeAsync().GetAwaiter().GetResult();
        var library = new LibraryViewModel(
            new SoundFileMetadataReader(), new AvaloniaFilePickerService(() => null), repo);
        library.LoadLibraryAsync().GetAwaiter().GetResult();
        var playback = new PlaybackViewModel(MakePlayer().Object, library);
        var editor = new MetadataEditorViewModel(new AvaloniaFilePickerService(() => null), library);
        var folders = new FoldersViewModel(library);
        var vm = new MainWindowViewModel(library, playback, editor, folders);
        var view = new FoldersView { DataContext = vm };
        var window = new Window { Content = view, Width = 1000, Height = 700 };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        return (vm, view, window);
    }

    private static (string dbPath, string root) CreateLibraryFiles()
    {
        var dbPath = Path.Combine(Path.GetTempPath(), $"tunevault-fvi-{Guid.NewGuid()}.db");
        var root = Path.Combine(Path.GetTempPath(), $"tunevault-fvi-{Guid.NewGuid()}");
        var albumA = Path.Combine(root, "AlbumA");
        var albumB = Path.Combine(root, "AlbumB");
        Directory.CreateDirectory(albumA);
        Directory.CreateDirectory(albumB);
        var files = new[]
        {
            Path.Combine(albumA, "01.mp3"), Path.Combine(albumA, "02.mp3"),
            Path.Combine(albumB, "03.mp3"), Path.Combine(albumB, "04.mp3"),
        };
        foreach (var f in files) File.WriteAllText(f, "dummy");

        var repo = new SqliteLibraryRepository(dbPath);
        repo.InitializeAsync().GetAwaiter().GetResult();
        repo.AddRangeAsync(new[]
        {
            new Track { FilePath = files[0], Title = "A1", Artist = "X", Duration = TimeSpan.FromSeconds(100) },
            new Track { FilePath = files[1], Title = "A2", Artist = "X", Duration = TimeSpan.FromSeconds(100) },
            new Track { FilePath = files[2], Title = "B1", Artist = "Y", Duration = TimeSpan.FromSeconds(100) },
            new Track { FilePath = files[3], Title = "B2", Artist = "Y", Duration = TimeSpan.FromSeconds(100) },
        }).GetAwaiter().GetResult();
        return (dbPath, root);
    }

    private static void Cleanup(string dbPath, string root)
    {
        try { Directory.Delete(root, recursive: true); } catch { }
        try { File.Delete(dbPath); } catch { }
        try { File.Delete(dbPath + "-wal"); } catch { }
        try { File.Delete(dbPath + "-shm"); } catch { }
    }

    private static (string dbPath, string root) CreateLongShortLibraryFiles(int longCount)
    {
        var dbPath = Path.Combine(Path.GetTempPath(), $"tunevault-fvi-{Guid.NewGuid()}.db");
        var root = Path.Combine(Path.GetTempPath(), $"tunevault-fvi-{Guid.NewGuid()}");
        var longFolder = Path.Combine(root, "Long");
        var shortFolder = Path.Combine(root, "Short");
        Directory.CreateDirectory(longFolder);
        Directory.CreateDirectory(shortFolder);

        var tracks = new List<Track>();
        for (var i = 0; i < longCount; i++)
        {
            var file = Path.Combine(longFolder, $"{i:000}.mp3");
            File.WriteAllText(file, "dummy");
            tracks.Add(new Track { FilePath = file, Title = $"L{i:000}", Artist = "X", Duration = TimeSpan.FromSeconds(100) });
        }
        for (var i = 0; i < 3; i++)
        {
            var file = Path.Combine(shortFolder, $"{i:000}.mp3");
            File.WriteAllText(file, "dummy");
            tracks.Add(new Track { FilePath = file, Title = $"S{i}", Artist = "Y", Duration = TimeSpan.FromSeconds(100) });
        }

        var repo = new SqliteLibraryRepository(dbPath);
        repo.InitializeAsync().GetAwaiter().GetResult();
        repo.AddRangeAsync(tracks).GetAwaiter().GetResult();
        return (dbPath, root);
    }

    [AvaloniaFact]
    public void BrowsingOtherFoldersWhilePlaying_StillRetrievesFolderSongs()
    {
        var (dbPath, root) = CreateLibraryFiles();
        try
        {
            var (vm, view, window) = CreateApp(dbPath);
            var folders = vm.Folders;
            var playback = vm.Playback;

            vm.CurrentTab = NavigationTab.Folders;
            Dispatcher.UIThread.RunJobs();

            var lists = view.GetVisualDescendants().OfType<ListBox>().ToList();
            Assert.Equal(2, lists.Count); // folder list + folder songs
            var folderList = lists[0];
            var songList = lists[1];

            // Open AlbumA and play its first song.
            folderList.SelectedItem = folders.Folders.Single(f => f.Name == "AlbumA");
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(2, folders.FolderSongs.Count);
            playback.PlayTrackCommand.Execute(folders.FolderSongs[0]);
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(2, songList.ItemCount);

            // Back to the folder list and browse AlbumB while AlbumA still plays.
            folders.BackToFoldersCommand.Execute(null);
            Dispatcher.UIThread.RunJobs();
            folderList.SelectedItem = folders.Folders.Single(f => f.Name == "AlbumB");
            Dispatcher.UIThread.RunJobs();

            Assert.True(folders.IsFolderDetailView);
            Assert.Equal(2, folders.FolderSongs.Count);
            Assert.Equal(new[] { "B1", "B2" }, folders.FolderSongs.Select(t => t.Title));
            Assert.Equal(2, songList.ItemCount);

            // Playing in AlbumB recaptures the queue from AlbumB.
            playback.PlayTrackCommand.Execute(folders.FolderSongs[0]);
            playback.NextCommand.Execute(null);
            Assert.Equal("B2", playback.NowPlayingTrack!.Title);

            window.Close();
        }
        finally { Cleanup(dbPath, root); }
    }

    [AvaloniaFact]
    public void TabRoundTripWhilePlaying_StillRetrievesFolderSongs()
    {
        var (dbPath, root) = CreateLibraryFiles();
        try
        {
            var (vm, view, window) = CreateApp(dbPath);
            var folders = vm.Folders;
            var playback = vm.Playback;

            vm.CurrentTab = NavigationTab.Folders;
            Dispatcher.UIThread.RunJobs();

            var lists = view.GetVisualDescendants().OfType<ListBox>().ToList();
            var folderList = lists[0];
            var songList = lists[1];

            folderList.SelectedItem = folders.Folders.Single(f => f.Name == "AlbumA");
            Dispatcher.UIThread.RunJobs();
            playback.PlayTrackCommand.Execute(folders.FolderSongs[0]);
            Dispatcher.UIThread.RunJobs();

            // Leave the Folders tab and come back while AlbumA plays.
            vm.CurrentTab = NavigationTab.AllSongs;
            Dispatcher.UIThread.RunJobs();
            vm.CurrentTab = NavigationTab.Folders;
            Dispatcher.UIThread.RunJobs();

            Assert.Equal(2, folders.Folders.Count);
            Assert.Null(folders.SelectedFolder);
            Assert.Empty(folders.FolderSongs);

            folderList.SelectedItem = folders.Folders.Single(f => f.Name == "AlbumB");
            Dispatcher.UIThread.RunJobs();

            Assert.Equal(new[] { "B1", "B2" }, folders.FolderSongs.Select(t => t.Title));
            Assert.Equal(2, songList.ItemCount);

            window.Close();
        }
        finally { Cleanup(dbPath, root); }
    }

    [AvaloniaFact]
    public void SwitchingFolders_ResetsSongListScrollAndExtent()
    {
        var (dbPath, root) = CreateLongShortLibraryFiles(60);
        try
        {
            var (vm, view, window) = CreateApp(dbPath);
            var folders = vm.Folders;

            vm.CurrentTab = NavigationTab.Folders;
            Dispatcher.UIThread.RunJobs();

            var lists = view.GetVisualDescendants().OfType<ListBox>().ToList();
            var folderList = lists[0];
            var songList = lists[1];

            // Long folder: scroll to the middle.
            folderList.SelectedItem = folders.Folders.Single(f => f.Name == "Long");
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            var scroll = songList.GetVisualDescendants().OfType<ScrollViewer>().First();
            Assert.True(scroll.Extent.Height > scroll.Viewport.Height);
            scroll.Offset = new Vector(0, (scroll.Extent.Height - scroll.Viewport.Height) / 2);
            window.UpdateLayout();
            Assert.True(scroll.Offset.Y > 0);

            // Short folder: no stale offset and no stale scrollbar.
            folders.BackToFoldersCommand.Execute(null);
            Dispatcher.UIThread.RunJobs();
            folderList.SelectedItem = folders.Folders.Single(f => f.Name == "Short");
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            window.UpdateLayout();
            Assert.Equal(3, folders.FolderSongs.Count);
            Assert.Equal(0d, scroll.Offset.Y);
            Assert.True(scroll.Extent.Height <= scroll.Viewport.Height,
                $"extent={scroll.Extent.Height} viewport={scroll.Viewport.Height}");

            // Back to the long folder: the bar must exist again (extent remeasured).
            folders.BackToFoldersCommand.Execute(null);
            Dispatcher.UIThread.RunJobs();
            folderList.SelectedItem = folders.Folders.Single(f => f.Name == "Long");
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            window.UpdateLayout();
            Assert.Equal(0d, scroll.Offset.Y);
            Assert.True(scroll.Extent.Height > scroll.Viewport.Height,
                $"extent={scroll.Extent.Height} viewport={scroll.Viewport.Height}");

            window.Close();
        }
        finally { Cleanup(dbPath, root); }
    }
}
