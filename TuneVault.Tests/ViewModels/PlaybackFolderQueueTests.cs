using Avalonia.Headless.XUnit;
using Moq;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TuneVault.Models;
using TuneVault.Services;
using TuneVault.ViewModels;
using Xunit;

namespace TuneVault.Tests.ViewModels;

public class PlaybackFolderQueueTests
{
    private static (FoldersViewModel folders, LibraryViewModel library, string dbPath, string root) CreateFolders()
    {
        var dbPath = Path.Combine(Path.GetTempPath(), $"tunevault-folder-queue-{Guid.NewGuid()}.db");
        var repo = new SqliteLibraryRepository(dbPath);
        repo.InitializeAsync().GetAwaiter().GetResult();

        var root = Path.Combine(Path.GetTempPath(), $"tunevault-folder-queue-{Guid.NewGuid()}");
        var albumA = Path.Combine(root, "AlbumA");
        var albumB = Path.Combine(root, "AlbumB");
        Directory.CreateDirectory(albumA);
        Directory.CreateDirectory(albumB);

        var files = new[]
        {
            Path.Combine(albumA, "01.mp3"),
            Path.Combine(albumA, "02.mp3"),
            Path.Combine(albumA, "03.mp3"),
            Path.Combine(albumB, "04.mp3"),
            Path.Combine(albumB, "05.mp3"),
        };
        foreach (var file in files) File.WriteAllText(file, "dummy");

        repo.AddRangeAsync(new[]
        {
            new Track { FilePath = files[0], Title = "A1", Artist = "X", Duration = TimeSpan.FromSeconds(100) },
            new Track { FilePath = files[1], Title = "A2", Artist = "X", Duration = TimeSpan.FromSeconds(100) },
            new Track { FilePath = files[2], Title = "A3", Artist = "X", Duration = TimeSpan.FromSeconds(100) },
            new Track { FilePath = files[3], Title = "B1", Artist = "Y", Duration = TimeSpan.FromSeconds(100) },
            new Track { FilePath = files[4], Title = "B2", Artist = "Y", Duration = TimeSpan.FromSeconds(100) },
        }).GetAwaiter().GetResult();

        var library = new LibraryViewModel(
            new SoundFileMetadataReader(),
            new AvaloniaFilePickerService(() => null),
            repo);
        library.LoadLibraryAsync().GetAwaiter().GetResult();
        library.CurrentTab = NavigationTab.Folders;

        var folders = new FoldersViewModel(library);
        folders.RefreshFolders();
        folders.SelectedFolder = folders.Folders.Single(f => f.Name == "AlbumA");
        return (folders, library, dbPath, root);
    }

    private static void Cleanup(string dbPath, string root)
    {
        try { Directory.Delete(root, recursive: true); } catch { }
        try { File.Delete(dbPath); } catch { }
        try { File.Delete(dbPath + "-wal"); } catch { }
        try { File.Delete(dbPath + "-shm"); } catch { }
    }

    private static Mock<IAudioPlayer> MakePlayer()
    {
        var player = new Mock<IAudioPlayer>();
        player.Setup(p => p.Load(It.IsAny<string>())).Returns(TimeSpan.FromSeconds(100));
        player.Setup(p => p.IsPlaying).Returns(false);
        return player;
    }

    private static Track FolderTrack(FoldersViewModel folders, string title) =>
        folders.FolderSongs.Single(t => t.Title == title);

    [AvaloniaFact]
    public void Next_StaysWithinSelectedFolder()
    {
        var (folders, library, dbPath, root) = CreateFolders();
        try
        {
            var vm = new PlaybackViewModel(MakePlayer().Object, library, folders: folders);
            vm.PlayTrackCommand.Execute(FolderTrack(folders, "A1"));

            vm.NextCommand.Execute(null);
            Assert.Equal("A2", vm.NowPlayingTrack!.Title);

            vm.NextCommand.Execute(null);
            Assert.Equal("A3", vm.NowPlayingTrack!.Title);

            vm.NextCommand.Execute(null);
            Assert.Equal("A3", vm.NowPlayingTrack!.Title);
            Assert.Equal("No next track in Folder.", library.ToastMessage);
        }
        finally { Cleanup(dbPath, root); }
    }

    [AvaloniaFact]
    public void Previous_StaysWithinSelectedFolder()
    {
        var (folders, library, dbPath, root) = CreateFolders();
        try
        {
            var vm = new PlaybackViewModel(MakePlayer().Object, library, folders: folders);
            vm.PlayTrackCommand.Execute(FolderTrack(folders, "A2"));

            vm.PreviousCommand.Execute(null);
            Assert.Equal("A1", vm.NowPlayingTrack!.Title);

            vm.PreviousCommand.Execute(null);
            Assert.Equal("A1", vm.NowPlayingTrack!.Title);
            Assert.Equal("Already at the first track of Folder.", library.ToastMessage);
        }
        finally { Cleanup(dbPath, root); }
    }

    [AvaloniaFact]
    public void Shuffle_NextVisitsOnlyFolderTracks()
    {
        var (folders, library, dbPath, root) = CreateFolders();
        try
        {
            var vm = new PlaybackViewModel(MakePlayer().Object, library, folders: folders);
            vm.ToggleShuffleCommand.Execute(null);
            vm.PlayTrackCommand.Execute(FolderTrack(folders, "A1"));

            var played = new HashSet<Guid> { vm.NowPlayingTrack!.Id };
            for (var i = 0; i < 2; i++)
            {
                vm.NextCommand.Execute(null);
                Assert.True(played.Add(vm.NowPlayingTrack!.Id), "a track repeated before the folder queue was exhausted");
            }

            Assert.Equal(3, played.Count);
            Assert.All(played, id => Assert.Contains(folders.FolderSongs, t => t.Id == id));

            vm.NextCommand.Execute(null);
            Assert.Equal("No next track in Folder.", library.ToastMessage);
        }
        finally { Cleanup(dbPath, root); }
    }

    [AvaloniaFact]
    public void CrossView_NextKeepsCapturedFolderQueue()
    {
        var (folders, library, dbPath, root) = CreateFolders();
        try
        {
            var vm = new PlaybackViewModel(MakePlayer().Object, library, folders: folders);
            vm.PlayTrackCommand.Execute(FolderTrack(folders, "A1"));

            library.CurrentTab = NavigationTab.AllSongs;
            vm.NextCommand.Execute(null);

            Assert.Equal("A2", vm.NowPlayingTrack!.Title);
        }
        finally { Cleanup(dbPath, root); }
    }
}
