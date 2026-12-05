# TuneVault

A modern, fast, and lightweight local music player desktop application built with **Avalonia UI** (.NET 9), **CommunityToolkit.Mvvm**, **NAudio 3**, and **TagLibSharp**.

## Features

- **Local Music Playback**: Decodes WAV, MP3, FLAC, OGG/Vorbis, Opus, and AIFF audio files using native `libsndfile` decoders (`SoundFileReader`).
- **Dynamic Library Views**: Tabbed navigation between **All Songs**, **My Favorites**, **Most Played**, **Albums**, **Album Artists**, **Artists**, **Genres**, and **Folders**.
  - **Albums view**: two-layer — album list (with cover art, track counts, year, and an "Unknown Album" bucket) drilling into the album's filtered track list.
  - **Album Artists view**: artist list → artist detail (all-songs entry + album list) → album songs / all-artist songs, with reusable track rows.
  - **Artists view**: two-layer — artist list (grouped by track artist, with track counts, year, and an "Unknown Artist" bucket) → all artist songs.
  - **Genres view**: two-layer — genre list (with track counts, year, and an "Unknown Genre" bucket) → all genre songs.
  - **My Favorites view**: flat list of favorited tracks with its own full sort controls and search-aware empty/no-results states.
  - **Most Played view**: flat list of tracks ordered by play count, with sort controls and search-aware empty/no-results states.
  - **Folders view**: two-layer — source-folder list (by track location) → that folder's songs, with search-aware no-results states.
- **Audio File & Folder Importing**: Add individual audio files or import entire directory trees with recursive scanning.
- **Persistent SQLite Library**: Added files and folders are stored in `library.db` beside `TuneVault.csproj`, so the library survives restarts. Set `TUNEVAULT_DB_PATH` to use a different location.
- **Duplicate Audio Detection**: Duplicate rules are enforced by the database — same file path, or the same title/artist pair — and reported with a warning modal.
- **Missing File Flagging**: Tracks whose file disappeared (or whose drive is offline) are flagged in the list instead of being deleted from the library.
- **Tag & Metadata Editor**: In-app modal dialog to view and update track metadata (Title, Artist, Album, Genre, Year) and embed/replace/remove cover art via TagLibSharp directly in files. Validates Year (empty → unknown; invalid input shows an inline error and blocks save) and shows a TrackRow-style toast on success.
- **Online Metadata Lookup (optional)**: Fetch title, artist, album, year, genre, and cover art from Last.fm inside the editor. Review results in a reusable row, apply them to the edit fields or apply only a cover image. Missing key, rate limits, or no connection fall back to an inline message; manual editing always works.
- **In-List Play Controls**: Play and pause songs directly from library rows, or use the dedicated Now Playing sidebar with a seek progress slider and volume control.
- **Now Playing Controls**: Shuffle, Previous, Play/Pause, Next, and Favorite buttons with Google Material Icons; volume slider inside the Now Playing panel.
- **Now Playing Subtitle**: Shows an appropriate prompt based on whether the library has tracks when nothing is playing.
- **Live Search**: Debounced (350ms) search bar at the top of the window filters the current view in memory by title, artist, album, and genre. Search is per view (All Songs / My Favorites / Most Played / Albums / Artists / Album Artists / Genres / Folders) and never switches tabs. Each view shows a clarifying no-results message and a "Clear Field" button when a search returns nothing.
- **Search-Aware Playback Context**: Playing a track from search results uses the filtered results as its navigation queue. Clearing the search restores the unfiltered collection of the active view as that queue and re-locates the current track by id — Previous/Next then follow the restored collection without restarting or replacing the playing track.
- **Reusable Track Rows**: A shared `TrackRow` control renders track rows consistently across All Songs, My Favorites, Albums, Album Artists, Artists, and Genres views, with "NOW PLAYING", favorite heart buttons, and metadata (including year/unknown genre).
- **Auto-Advance**: When a track finishes, playback moves to the next track in the queue it was started from (respecting that view's active sort). Stops at the end of the queue with a "Last track" toast — no wrap-around.
- **Shuffle**: Material-icon toggle in the Now Playing transport shuffles the captured queue (the view the track was started from) with the current track first, so each track plays once. Turning it off restores that view's sort order without restarting playback.
- **Favorites**: Google Material `Heart` / `HeartOutline` buttons on every track row and in the Now Playing panel toggle a per-track favorite, persisted in SQLite. The toggle shows an "Added to favorites" / "Removed from favorites" toast and never interrupts playback; playing from My Favorites keeps Next/Prev inside that list.
- **Most Played**: Starting a track increments its persisted play count, and the Most Played tab lists tracks by play count.
- **Lyrics View**: A Google Material `QueueMusic` button in the Now Playing panel opens a focused lyrics screen with an `ArrowBack` button to return. Synced `.lrc` sidecar files (same folder and base name as the audio) or embedded plain lyrics highlight the current line as playback advances; the older lines scroll up while the active line stays in view, and after the last line the sequence wraps back to the first. Missing lyrics show a helpful empty state, and the background cover art blurs more so only the lines stand out. No online lookup and no database change.
- **Resume Last Session**: Closing the window saves the last track, position, and shuffle mode to SQLite. On the next start the track is restored paused at that position (never auto-plays); pressing Play resumes from there. Queue context (album/search) is not restored — Next/Prev fall back to All Songs.
- **Context-Aware Boundary Toasts**: Next/Prev at list boundaries report which view hit the boundary (All Songs / Favorites / Most Played / Album / Artist Songs / Album Artist Songs / Genre / Folder).
- **Album-Count Tiles**: The Album Artists list shows per-artist album counts ("1 Album" / "N Albums") instead of track counts.
- **Unknown Year Display**: Tracks with a missing year show "Unknown Year" in the track row and leave the edit field blank.
- **Context-Aware Sorting**: Each view has its own sort controls and valid sort options; list layers sort by name/artist/genre/year, while song layers sort by track fields. Switching tabs or drill-down levels resets to that view's default sort field and ascending order.
- **Clear Search & No-Results States**: When a search returns no results, views show a clarifying message and a "Clear Field" button that resets the search and restores all rows.
- **Accurate Playback Indicators**: Track rows clear "NOW PLAYING" and revert to the play icon when playback moves to another track or stops at the end of the queue; selecting a new track marks only that row as playing.
- **Material Icons**: Google Material Icons (via `Material.Icons.Avalonia`) for navigation, playback, and UI controls.
- **Fluent Design System**: Dark-themed UI built on Avalonia's fluent resources, with high-contrast dialog overlays.
- **Cross-Platform Audio Architecture**: Native ALSA playback on Linux (`AlsaOut`) and WASAPI on Windows (`WasapiPlayer`).

## Requirements

- **.NET 9 SDK**, pinned to **9.0.320** by `global.json`
- **Linux Native Dependencies**:
  - `libasound2`
  - `libsndfile1`
  - Details and per-OS notes: `docs/AUDIO.md`.

## Getting Started

### Build

> If `dotnet --version` prints 8.x, use the SDK 9 shim at `~/.local/bin/dotnet` (see `AGENTS.md`).

```bash
dotnet build TuneVault.csproj
```

### Run

```bash
dotnet run --project TuneVault.csproj
```

### Test

```bash
cd TuneVault.Tests && dotnet test
```

One test: `cd TuneVault.Tests && dotnet test --filter "FullyQualifiedName~<TestName>"`

### Optional: Last.fm metadata lookup

Set the `AUDIOMETA_API_KEY` (or `LASTFM_API_KEY`) environment variable, or create a gitignored `appsettings.local.json` in the project root:

```json
{
  "LastFm": {
    "ApiKey": "YOUR_LASTFM_API_KEY"
  }
}
```

Without a key or an internet connection, the metadata editor keeps working in manual mode and shows an inline lookup message.

## Tech Stack

- **Framework**: Avalonia UI 11.3.12 (.NET 9)
- **MVVM**: CommunityToolkit.Mvvm 8.4.2
- **Audio Output & Decoding**: NAudio 3.3.0 (`NAudio.Core`, `NAudio.Alsa`, `NAudio.SoundFile`, `NAudio.Wasapi`)
- **Metadata & ID3 Tags**: TagLibSharp 2.3.0
- **Online Metadata**: Last.fm Web API via `HttpClient` (`LastFmService` behind `IAudiometaService`)
- **Persistence**: SQLite via `Microsoft.Data.Sqlite` 9.0.22
- **Icons**: Material.Icons.Avalonia 2.4.1
- **Testing**: xUnit + Avalonia.Headless.XUnit + Moq

## Persistence

- Library is stored in `library.db` in the project folder (beside `TuneVault.csproj`); override with the `TUNEVAULT_DB_PATH` environment variable. Run the app from the project root — a different working directory with no override creates an empty DB there. The DB files are git-ignored.
- Schema is versioned (`PRAGMA user_version`, currently 5) and created/migrated idempotently by `ILibraryRepository.InitializeAsync()` on startup: v2 `album_artist`, v3 `playback_state`, v4 `tracks.is_favorite` (default 0), v5 `tracks.play_count` (default 0).
- Duplicate rules are enforced by the database (same file path, or same title/artist). Imports report per-row outcomes.
- Removing a track deletes the row and its cover art, never the file on disk.

## Architecture & Code Structure

- `Program.cs` / `App.axaml.cs`: Application entry point and composition root; `App.axaml.cs` also resolves the optional Last.fm API key and constructs `LastFmService`.
- `ViewModels/MainWindowViewModel.cs`: Thin window shell; owns tab navigation and exposes the feature ViewModels.
- `ViewModels/LibraryViewModel.cs`: Track collection, selection, imports, duplicate/delete confirmations, search, album/artist grouping, in-memory filtering, and sort state; raises `SearchCleared` after a search clear rebuild.
- `ViewModels/PlaybackViewModel.cs`: Audio transport, now playing state, progress, volume, auto-advance, captured navigation queue, and Next/Previous navigation.
- `ViewModels/MetadataEditorViewModel.cs`: Tag/cover-art editor modal, metadata saving, and Last.fm lookup/apply commands.
- `ViewModels/NavigationTab.cs`: Tab identifiers used by the shell and library views.
- `Models/Track.cs`: Observable domain model for tracks (incl. AlbumArtist, EffectiveAlbumArtist).
- `Models/AlbumSummary.cs`: Read-model for album tiles (name, track count, cover art).
- `Models/ArtistSummary.cs`: Read-model for artist tiles (name, track count, cover art).
- `Models/GenreSummary.cs`: Read-model for genre tiles (name, track count, cover art, total duration).
- `Services/`:
  - `IAudioPlayer` / `NaudioAudioPlayer`: Audio engine abstraction.
  - `IAudioMetadataReader` / `SoundFileMetadataReader`: TagLibSharp and SoundFileReader metadata parser (incl. AlbumArtist).
  - `IAudiometaService` / `LastFmService`: Optional online track/artist lookup and cover downloads; all failures degrade to empty results.
  - `IFilePickerService` / `AvaloniaFilePickerService`: Audio and image file selection.
  - `ILibraryRepository` / `SqliteLibraryRepository`: SQLite library storage, duplicate rules, schema v5 (album_artist, playback_state, is_favorite, play_count), and migrations.
  - `ILyricsService` / `LyricsService` + `LrcParser`: reads a same-folder `.lrc` sidecar first, then embedded plain lyrics, and parses line timestamps into display lines.
  - `LibraryKeys`: Path/identity normalization shared by imports and the database.
- `Views/`:
  - `MainWindow.axaml`: Main window layout with header, search bar, navigation sidebar, dynamic content, now playing sidebar, toast overlay, and modal overlays.
  - `AllSongsView.axaml`, `FavoritesView.axaml`, `MostPlayedView.axaml`, `AlbumsView.axaml`, `AlbumArtistsView.axaml`, `ArtistsView.axaml`, `GenresView.axaml`, `FoldersView.axaml`: Library view tabs.
  - `LyricsView.axaml` / `LyricsView.axaml.cs`: focused lyrics panel that swaps with the default Now Playing content; the code-behind anchors the active line by setting `ScrollViewer.Offset`.
  - `TrackRow.axaml`: Reusable track row control shared across views (cover, title, artist/album, play count in Most Played, favorite heart, play/pause, duration, edit, NOW PLAYING indicator).
  - `AudiometaTrackRow.axaml`: Reusable row for Last.fm search results, with an "Use" button to apply metadata.
- `App.axaml`: Application styles and shared resources (including `TrackRowTemplate`, `AudiometaTrackRowTemplate`, and `AlbumRowTemplate`).
- `TuneVault.Tests/`: xUnit test project (Models, Services, ViewModels, Views smoke tests); online lookup is tested with a mocked `IAudiometaService`, so the suite needs no network.
