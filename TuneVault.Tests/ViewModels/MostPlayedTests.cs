using Avalonia.Headless.XUnit;
using Moq;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using TuneVault.Models;
using TuneVault.Services;
using TuneVault.ViewModels;
using Xunit;

namespace TuneVault.Tests.ViewModels;

public class MostPlayedTests
{
    private static (LibraryViewModel library, SqliteLibraryRepository repo, string dbPath, List<string> tempFiles) CreateLibrary(int count)
    {
        var dbPath = Path.Combine(Path.GetTempPath(), $"tunevault-mostplayed-{Guid.NewGuid()}.db");
        var repo = new SqliteLibraryRepository(dbPath);
        repo.InitializeAsync().GetAwaiter().GetResult();
        var library = new LibraryViewModel(new SoundFileMetadataReader(), new AvaloniaFilePickerService(() => null), repo);

        var tempFiles = new List<string>();
        var tracks = new List<Track>();
        for (var i = 0; i < count; i++)
        {
            var file = Path.Combine(Path.GetTempPath(), $"tunevault-mostplayed-audio-{Guid.NewGuid()}.mp3");
            File.WriteAllText(file, "dummy");
            tempFiles.Add(file);
            tracks.Add(new Track { FilePath = file, Title = $"Song{i}", Artist = "A", Duration = TimeSpan.FromSeconds(100) });
        }
        repo.AddRangeAsync(tracks).GetAwaiter().GetResult();
        library.LoadLibraryAsync().GetAwaiter().GetResult();
        return (library, repo, dbPath, tempFiles);
    }

    private static Mock<IAudioPlayer> MakePlayer()
    {
        var player = new Mock<IAudioPlayer>();
        player.Setup(p => p.Load(It.IsAny<string>())).Returns(TimeSpan.FromSeconds(100));
        player.Setup(p => p.IsPlaying).Returns(false);
        return player;
    }

    // Same track-end simulation used by PlaybackNavigationTests, but also plays
    // the track first so each call represents one complete listen.
    private static void PlayToEnd(Mock<IAudioPlayer> player, PlaybackViewModel playback, Track track)
    {
        playback.PlayTrackCommand.Execute(track);
        player.Setup(p => p.IsPlaying).Returns(false);
        player.Setup(p => p.Position).Returns(TimeSpan.FromSeconds(100));
        player.Setup(p => p.Duration).Returns(TimeSpan.FromSeconds(100));
        playback.IsPlaying = true;
        playback.RefreshPlayback();
    }

    private static void Cleanup(string dbPath, List<string> tempFiles)
    {
        foreach (var f in tempFiles) try { File.Delete(f); } catch { }
        try { File.Delete(dbPath); } catch { }
        try { File.Delete(dbPath + "-wal"); } catch { }
        try { File.Delete(dbPath + "-shm"); } catch { }
    }

    // The count write is fire-and-forget so it never blocks playback; poll briefly
    // before asserting on the database.
    private static async Task WaitForPlayCountAsync(SqliteLibraryRepository repo, Guid id, int expected)
    {
        for (var i = 0; i < 50; i++)
        {
            if ((await repo.LoadAllAsync()).First(t => t.Id == id).PlayCount == expected) return;
            await Task.Delay(20);
        }
        Assert.Equal(expected, (await repo.LoadAllAsync()).First(t => t.Id == id).PlayCount);
    }

    [AvaloniaFact]
    public void CompletingTracks_IncrementsCountAndRanksDescending()
    {
        var (library, repo, dbPath, files) = CreateLibrary(3);
        try
        {
            var player = MakePlayer();
            var playback = new PlaybackViewModel(player.Object, library, repo);
            Assert.Empty(library.MostPlayedTracks);
            Assert.True(library.ShowMostPlayedEmpty);

            PlayToEnd(player, playback, library.Tracks[0]);
            PlayToEnd(player, playback, library.Tracks[0]);
            PlayToEnd(player, playback, library.Tracks[1]);

            Assert.Equal(new[] { "Song0", "Song1" }, library.MostPlayedTracks.Select(t => t.Title));
            Assert.Equal(2, library.Tracks[0].PlayCount);
            Assert.Equal(1, library.Tracks[1].PlayCount);
            Assert.False(library.ShowMostPlayedEmpty);
        }
        finally { Cleanup(dbPath, files); }
    }

    [AvaloniaFact]
    public void MostPlayed_SortByTitleAndDirection()
    {
        var (library, repo, dbPath, files) = CreateLibrary(3);
        try
        {
            var player = MakePlayer();
            var playback = new PlaybackViewModel(player.Object, library, repo);
            PlayToEnd(player, playback, library.Tracks[0]);
            PlayToEnd(player, playback, library.Tracks[0]);
            PlayToEnd(player, playback, library.Tracks[1]);

            library.CurrentTab = NavigationTab.MostPlayed;
            Assert.Equal(SortContext.MostPlayedTracks, library.SortContext);
            Assert.Equal(TrackSortField.PlayCount, library.SortField);
            Assert.True(library.IsSortDescending);
            Assert.Equal(new[] { "Song0", "Song1" }, library.MostPlayedTracks.Select(t => t.Title));

            // Changing the field keeps the current direction; flip to ascending first.
            library.IsSortDescending = false;
            library.SortField = TrackSortField.Title;
            Assert.Equal(new[] { "Song0", "Song1" }, library.MostPlayedTracks.Select(t => t.Title));

            library.IsSortDescending = true;
            Assert.Equal(new[] { "Song1", "Song0" }, library.MostPlayedTracks.Select(t => t.Title));
        }
        finally { Cleanup(dbPath, files); }
    }

    [AvaloniaFact]
    public void SortingMostPlayed_RebuildsPlaybackQueue()
    {
        var (library, repo, dbPath, files) = CreateLibrary(3);
        try
        {
            var player = MakePlayer();
            var playback = new PlaybackViewModel(player.Object, library, repo);
            PlayToEnd(player, playback, library.Tracks[0]);
            PlayToEnd(player, playback, library.Tracks[0]);
            PlayToEnd(player, playback, library.Tracks[1]);

            library.CurrentTab = NavigationTab.MostPlayed;
            playback.PlayTrackCommand.Execute(library.MostPlayedTracks[0]);

            library.SortField = TrackSortField.Title;
            library.IsSortDescending = false;
            playback.NextCommand.Execute(null);

            Assert.Equal("Song1", playback.NowPlayingTrack!.Title);
        }
        finally { Cleanup(dbPath, files); }
    }

    [AvaloniaFact]
    public void PlayStartAndMidTrackSkip_DoNotIncrement()
    {
        var (library, repo, dbPath, files) = CreateLibrary(3);
        try
        {
            var player = MakePlayer();
            var playback = new PlaybackViewModel(player.Object, library, repo);

            playback.PlayTrackCommand.Execute(library.Tracks[0]);
            playback.NextCommand.Execute(null);

            Assert.All(library.Tracks, t => Assert.Equal(0, t.PlayCount));
            Assert.Empty(library.MostPlayedTracks);
        }
        finally { Cleanup(dbPath, files); }
    }

    [AvaloniaFact]
    public void SeekToEnd_DoesNotIncrement_ButStillAdvances()
    {
        var (library, repo, dbPath, files) = CreateLibrary(3);
        try
        {
            var player = MakePlayer();
            var playback = new PlaybackViewModel(player.Object, library, repo);
            var played = library.Tracks[0];

            playback.PlayTrackCommand.Execute(played);
            playback.PositionSeconds = 100; // user drags the slider to the end
            player.Setup(p => p.IsPlaying).Returns(false);
            player.Setup(p => p.Position).Returns(TimeSpan.FromSeconds(100));
            player.Setup(p => p.Duration).Returns(TimeSpan.FromSeconds(100));
            playback.IsPlaying = true;
            playback.RefreshPlayback();

            Assert.Equal(0, played.PlayCount);
            Assert.Empty(library.MostPlayedTracks);
            Assert.Equal("Song1", playback.NowPlayingTrack!.Title);
        }
        finally { Cleanup(dbPath, files); }
    }

    [AvaloniaFact]
    public void SeekForwardThenEnd_DoesNotIncrement()
    {
        var (library, repo, dbPath, files) = CreateLibrary(2);
        try
        {
            var player = MakePlayer();
            var playback = new PlaybackViewModel(player.Object, library, repo);
            var played = library.Tracks[0];

            playback.PlayTrackCommand.Execute(played);
            playback.PositionSeconds = 50; // user skips ahead, then listens to the end
            player.Setup(p => p.IsPlaying).Returns(false);
            player.Setup(p => p.Position).Returns(TimeSpan.FromSeconds(100));
            player.Setup(p => p.Duration).Returns(TimeSpan.FromSeconds(100));
            playback.IsPlaying = true;
            playback.RefreshPlayback();

            Assert.Equal(0, played.PlayCount);
            Assert.Empty(library.MostPlayedTracks);
        }
        finally { Cleanup(dbPath, files); }
    }

    [AvaloniaFact]
    public void CompletingLastTrack_IncrementsWithoutWrapping()
    {
        var (library, repo, dbPath, files) = CreateLibrary(2);
        try
        {
            var player = MakePlayer();
            var playback = new PlaybackViewModel(player.Object, library, repo);
            var last = library.Tracks[1];

            PlayToEnd(player, playback, last);

            Assert.Equal(1, last.PlayCount);
            Assert.Equal(new[] { "Song1" }, library.MostPlayedTracks.Select(t => t.Title));
            Assert.Equal("No next track in All Songs.", library.ToastMessage);
        }
        finally { Cleanup(dbPath, files); }
    }

    [AvaloniaFact]
    public async Task PlayCount_PersistsAcrossReload()
    {
        var (library, repo, dbPath, files) = CreateLibrary(2);
        try
        {
            var player = MakePlayer();
            var playback = new PlaybackViewModel(player.Object, library, repo);
            var track = library.Tracks[0];
            PlayToEnd(player, playback, track);
            await WaitForPlayCountAsync(repo, track.Id, 1);

            var reloaded = new SqliteLibraryRepository(dbPath);
            Assert.Equal(1, (await reloaded.LoadAllAsync()).Single(t => t.Id == track.Id).PlayCount);
        }
        finally { Cleanup(dbPath, files); }
    }

    [AvaloniaFact]
    public void RestoreSession_DoesNotIncrementPlayCount()
    {
        var (library, repo, dbPath, files) = CreateLibrary(2);
        try
        {
            repo.SavePlaybackStateAsync(library.Tracks[1].Id, 30, false).GetAwaiter().GetResult();
            var playback = new PlaybackViewModel(MakePlayer().Object, library, repo);

            playback.RestoreSessionAsync().GetAwaiter().GetResult();

            Assert.Empty(library.MostPlayedTracks);
            Assert.All(library.Tracks, t => Assert.Equal(0, t.PlayCount));
        }
        finally { Cleanup(dbPath, files); }
    }

    [AvaloniaFact]
    public async Task Search_FiltersRanking()
    {
        var (library, repo, dbPath, files) = CreateLibrary(3);
        try
        {
            var player = MakePlayer();
            var playback = new PlaybackViewModel(player.Object, library, repo);
            PlayToEnd(player, playback, library.Tracks[0]);
            PlayToEnd(player, playback, library.Tracks[1]);

            library.SearchText = "Song1";
            await library.ReloadSortedAsync();
            Assert.Equal(new[] { "Song1" }, library.MostPlayedTracks.Select(t => t.Title));
            Assert.False(library.ShowMostPlayedNoResults);

            library.SearchText = "nope";
            await library.ReloadSortedAsync();
            Assert.Empty(library.MostPlayedTracks);
            Assert.True(library.ShowMostPlayedNoResults);
        }
        finally { Cleanup(dbPath, files); }
    }

    [AvaloniaFact]
    public void PlayingFromMostPlayed_NextStaysInRanking()
    {
        var (library, repo, dbPath, files) = CreateLibrary(3);
        try
        {
            var player = MakePlayer();
            var playback = new PlaybackViewModel(player.Object, library, repo);
            PlayToEnd(player, playback, library.Tracks[0]);
            PlayToEnd(player, playback, library.Tracks[0]);
            PlayToEnd(player, playback, library.Tracks[1]);

            library.CurrentTab = NavigationTab.MostPlayed;
            var fromRanking = library.MostPlayedTracks[0];
            playback.PlayTrackCommand.Execute(fromRanking);

            library.CurrentTab = NavigationTab.AllSongs;
            playback.NextCommand.Execute(null);

            Assert.Equal("Song1", playback.NowPlayingTrack!.Title);
            playback.NextCommand.Execute(null);
            Assert.Equal("No next track in Most Played.", library.ToastMessage);
        }
        finally { Cleanup(dbPath, files); }
    }

    [AvaloniaFact]
    public void Remove_DropsRankedRow()
    {
        var (library, repo, dbPath, files) = CreateLibrary(2);
        try
        {
            var player = MakePlayer();
            var playback = new PlaybackViewModel(player.Object, library, repo);
            PlayToEnd(player, playback, library.Tracks[0]);
            var played = library.Tracks[0];

            library.Remove(played);

            Assert.Empty(library.MostPlayedTracks);
            Assert.False(library.HasMostPlayedTracks);
        }
        finally { Cleanup(dbPath, files); }
    }
}
