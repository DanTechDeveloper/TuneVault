using Avalonia.Headless.XUnit;
using Moq;
using System;
using System.IO;
using System.Threading;
using TuneVault.Models;
using TuneVault.Services;
using TuneVault.ViewModels;
using Xunit;

namespace TuneVault.Tests.ViewModels;

public class PlaybackLyricsTests
{
    private static (LibraryViewModel library, PlaybackViewModel playback, Mock<IAudioPlayer> player,
        Mock<ILyricsService> lyrics, Track track, string dbPath, string tempFile) Create(
        LyricsResult lyricsResult)
    {
        var dbPath = Path.Combine(Path.GetTempPath(), $"tunevault-lyrics-{Guid.NewGuid()}.db");
        var repo = new SqliteLibraryRepository(dbPath);
        repo.InitializeAsync().GetAwaiter().GetResult();
        var library = new LibraryViewModel(new SoundFileMetadataReader(), new AvaloniaFilePickerService(() => null), repo);

        var tempFile = Path.Combine(Path.GetTempPath(), $"tunevault-lyrics-audio-{Guid.NewGuid()}.mp3");
        File.WriteAllText(tempFile, "dummy");
        var track = new Track
        {
            FilePath = tempFile,
            Title = "Song",
            Artist = "Artist",
            Duration = TimeSpan.FromSeconds(100),
        };
        repo.AddRangeAsync(new[] { track }).GetAwaiter().GetResult();
        library.LoadLibraryAsync().GetAwaiter().GetResult();

        var position = TimeSpan.Zero;
        var player = new Mock<IAudioPlayer>();
        player.Setup(p => p.Load(It.IsAny<string>())).Returns(TimeSpan.FromSeconds(100));
        player.Setup(p => p.IsPlaying).Returns(false);
        player.Setup(p => p.Position).Returns(() => position);
        player.Setup(p => p.Duration).Returns(TimeSpan.FromSeconds(100));

        var lyrics = new Mock<ILyricsService>();
        lyrics.Setup(s => s.LoadAsync(It.IsAny<Track>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(lyricsResult);

        var playback = new PlaybackViewModel(player.Object, library, null, lyrics.Object);
        return (library, playback, player, lyrics, track, dbPath, tempFile);
    }

    private static void Cleanup(string dbPath, string tempFile)
    {
        foreach (var path in new[] { tempFile, dbPath, dbPath + "-wal", dbPath + "-shm" })
        {
            try { File.Delete(path); } catch { }
        }
    }

    private static LyricsResult TwoLines() => new(
        new[]
        {
            new LyricLine(TimeSpan.Zero, "First"),
            new LyricLine(TimeSpan.FromSeconds(10), "Second"),
        },
        true,
        "lrc");

    [AvaloniaFact]
    public async Task OpenLyrics_LoadsLines_AndCloseTogglesView()
    {
        var (_, playback, _, _, track, dbPath, tempFile) = Create(TwoLines());
        try
        {
            playback.PlayTrackCommand.Execute(track);
            await playback.OpenLyricsCommand.ExecuteAsync(null);

            Assert.True(playback.IsLyricsView);
            Assert.True(playback.HasLyrics);
            Assert.Equal(2, playback.Lyrics.Count);
            Assert.Equal("First", playback.ActiveLyricLine!.Text);

            playback.CloseLyricsCommand.Execute(null);
            Assert.False(playback.IsLyricsView);
        }
        finally { Cleanup(dbPath, tempFile); }
    }

    [AvaloniaFact]
    public async Task RefreshPlayback_MovesActiveLineWithPosition()
    {
        var (_, playback, _, _, track, dbPath, tempFile) = Create(TwoLines());
        try
        {
            playback.PlayTrackCommand.Execute(track);
            await playback.OpenLyricsCommand.ExecuteAsync(null);

            // Mock player position comes from the closure captured in Create.
            playback.RefreshPlayback();
            Assert.Equal("First", playback.ActiveLyricLine!.Text);

            // Seek to the second (last) line's timestamp via the slider-bound property.
            playback.PositionSeconds = 10;
            Assert.Equal("Second", playback.ActiveLyricLine!.Text);
            Assert.True(playback.Lyrics[1].IsActive);
            Assert.False(playback.Lyrics[0].IsActive);
        }
        finally { Cleanup(dbPath, tempFile); }
    }

    [AvaloniaFact]
    public async Task UpdateActiveLyric_StaysOnLastLineAfterLastTimestamp_ClearsAtTrackEnd()
    {
        var lines = new[]
        {
            new LyricLine(TimeSpan.Zero, "First"),
            new LyricLine(TimeSpan.FromSeconds(10), "Second"),
            new LyricLine(TimeSpan.FromSeconds(20), "Last"),
        };
        var (_, playback, _, _, track, dbPath, tempFile) = Create(new LyricsResult(lines, true, "lrc"));
        try
        {
            playback.PlayTrackCommand.Execute(track);
            await playback.OpenLyricsCommand.ExecuteAsync(null);

            playback.PositionSeconds = 20;
            Assert.Equal("Last", playback.ActiveLyricLine!.Text);

            // Past the last timestamp, keep the last line active (no wrap/jump).
            playback.PositionSeconds = 25;
            Assert.Equal("Last", playback.ActiveLyricLine!.Text);
            Assert.True(playback.Lyrics[2].IsActive);
            Assert.False(playback.Lyrics[0].IsActive);

            playback.PositionSeconds = 99;
            Assert.Equal("Last", playback.ActiveLyricLine!.Text);

            // Near track end (duration 100s), clear highlight.
            playback.PositionSeconds = 99.6;
            Assert.Null(playback.ActiveLyricLine);
            Assert.False(playback.Lyrics[2].IsActive);
        }
        finally { Cleanup(dbPath, tempFile); }
    }

    [AvaloniaFact]
    public async Task OpenLyrics_NoLyrics_ShowsStatus()
    {
        var (_, playback, _, _, track, dbPath, tempFile) = Create(LyricsResult.Empty);
        try
        {
            playback.PlayTrackCommand.Execute(track);
            await playback.OpenLyricsCommand.ExecuteAsync(null);

            Assert.True(playback.IsLyricsView);
            Assert.False(playback.HasLyrics);
            Assert.Contains("No lyrics", playback.LyricsStatusText);
        }
        finally { Cleanup(dbPath, tempFile); }
    }

    [AvaloniaFact]
    public async Task MetadataEdit_RaisesLyricsNowPlayingProperties()
    {
        var (library, playback, _, _, track, dbPath, tempFile) = Create(TwoLines());
        try
        {
            playback.PlayTrackCommand.Execute(track);
            await playback.OpenLyricsCommand.ExecuteAsync(null);

            var raised = new System.Collections.Generic.List<string>();
            playback.PropertyChanged += (_, e) => raised.Add(e.PropertyName ?? "");

            track.Title = "Nadarang";
            track.Genre = "OPM";
            track.Year = 2020;
            library.ApplyTrackMetadata(track);

            Assert.Equal("Nadarang", playback.NowPlayingTitle);
            Assert.Equal("OPM - 2020", playback.NowPlayingGenreDisplay);
            Assert.Contains(nameof(PlaybackViewModel.NowPlayingTitle), raised);
            Assert.Contains(nameof(PlaybackViewModel.NowPlayingGenreDisplay), raised);
            Assert.Contains(nameof(PlaybackViewModel.NowPlayingTrack), raised);
        }
        finally { Cleanup(dbPath, tempFile); }
    }

    [AvaloniaFact]
    public void TrackSwitch_UpdatesNowPlayingGenreDisplay()
    {
        var (library, playback, _, _, track, dbPath, tempFile) = Create(TwoLines());
        var tempFile2 = Path.Combine(Path.GetTempPath(), $"tunevault-lyrics-audio-{Guid.NewGuid()}.mp3");
        try
        {
            track.Genre = "OPM";
            track.Year = 2018;
            playback.PlayTrackCommand.Execute(track);
            Assert.Equal("OPM - 2018", playback.NowPlayingGenreDisplay);

            File.WriteAllText(tempFile2, "dummy");
            var track2 = new Track
            {
                FilePath = tempFile2,
                Title = "Song 2",
                Artist = "Artist 2",
                Genre = "Rock",
                Year = 1999,
                Duration = TimeSpan.FromSeconds(100),
            };
            library.Tracks.Add(track2);

            var raised = new System.Collections.Generic.List<string>();
            playback.PropertyChanged += (_, e) => raised.Add(e.PropertyName ?? "");

            playback.PlayTrackCommand.Execute(track2);

            Assert.Equal("Rock - 1999", playback.NowPlayingGenreDisplay);
            Assert.Contains(nameof(PlaybackViewModel.NowPlayingGenreDisplay), raised);
        }
        finally
        {
            try { File.Delete(tempFile2); } catch { }
            Cleanup(dbPath, tempFile);
        }
    }
}
