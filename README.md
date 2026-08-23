# MusicTagger

A .NET 10 CLI tool for tagging, renaming, and organizing music files (FLAC/MP3). Supports Discogs and MusicBrainz auto-tagging with multi-source cover art downloads.

## Features

- **Auto-tagging** via Discogs (primary), MusicBrainz, and FreeDB (offline)
- **Source comparison** - highlights mismatches between tag sources for verification
- **Cover art** from Discogs (primary), Cover Art Archive, iTunes, Deezer, and local files
- **Multi-disc album** support (detects and handles cd1/cd2, Disc 1/Disc 2 structures)
- **Batch processing** of entire artist folders
- **Track renaming** to `NN Title.ext` format
- **Album folder renaming** to `YYYY AlbumName` format
- **Cleanup** of junk files (Windows Media Player cache, etc.)

## Installation

```bash
dotnet build
```

## Usage

```bash
MusicTagger <command> [options]
```

### Global options

These apply to any command and help keep terminal output clearer in interactive use:

- `--verbose` - show more progress details
- `--quiet` - hide informational output and only show critical messages
- `--no-color` - disable ANSI color output for plain terminals

## Commands

### autotag

Auto-tag album using MusicBrainz metadata lookup.

```bash
MusicTagger autotag <path> [options]
```

| Option | Description |
|--------|-------------|
| `--artist <name>` | Artist name hint for better matching |
| `--interactive` | Confirm before applying tags (default: true) |

**Example:**
```bash
MusicTagger autotag "C:\Music\Deep Purple\Machine Head"
MusicTagger autotag "C:\Music\Album" --artist "Deep Purple" --interactive false
```

---

### set-tag

Set a specific tag on audio files.

```bash
MusicTagger set-tag <path> --tag <name> --value <value> [options]
```

| Option | Description |
|--------|-------------|
| `--tag <name>` | Tag name to set (required) |
| `--value <value>` | Value to set (required) |
| `--recursive` | Process subfolders |

**Supported tags:** title, artist, albumartist, album, track, trackcount, disc, disccount, year, genre, composer, comment, lyrics

**Example:**
```bash
MusicTagger set-tag "C:\Music\Album" --tag genre --value "Hard Rock"
MusicTagger set-tag "C:\Music\Album" --tag year --value "1972" --recursive
```

---

### rename-tracks

Rename audio files to `NN Title.ext` format (e.g., `01 Hush.mp3`).

```bash
MusicTagger rename-tracks <path> [options]
```

| Option | Description |
|--------|-------------|
| `--dry-run` | Preview changes without renaming |

**Example:**
```bash
MusicTagger rename-tracks "C:\Music\Album" --dry-run
MusicTagger rename-tracks "C:\Music\Album"
```

---

### rename-folder

Rename album folder to `YYYY AlbumName` format (e.g., `1972 Machine Head`).

```bash
MusicTagger rename-folder <path> [options]
```

| Option | Description |
|--------|-------------|
| `--dry-run` | Preview changes without renaming |

**Example:**
```bash
MusicTagger rename-folder "C:\Music\Deep Purple\Machine Head" --dry-run
MusicTagger rename-folder "C:\Music\Deep Purple\Machine Head"
```

---

### download-art

Download cover art from Cover Art Archive (requires MusicBrainz Release ID in tags).

```bash
MusicTagger download-art <path> [options]
```

| Option | Description |
|--------|-------------|
| `--min-size <pixels>` | Minimum image dimension (default: 500) |

**Output:** Embeds art in audio files AND saves as `folder.jpg`, `cover.jpg`, `album.jpg`

**Example:**
```bash
MusicTagger download-art "C:\Music\Album"
MusicTagger download-art "C:\Music\Album" --min-size 1500
```

---

### embed-art

Embed cover art from local image file into audio files.

```bash
MusicTagger embed-art <path> [options]
```

| Option | Description |
|--------|-------------|
| `--image <file>` | Path to image file (auto-detects folder.jpg, cover.jpg if not specified) |
| `--min-size <pixels>` | Minimum image dimension (default: 500) |

**Output:** Embeds art in audio files AND saves as `folder.jpg`, `cover.jpg`, `album.jpg`

**Example:**
```bash
MusicTagger embed-art "C:\Music\Album"
MusicTagger embed-art "C:\Music\Album" --image "D:\artwork\cover.png"
```

---

### extract-cover

Extract embedded cover art from an audio file.

```bash
MusicTagger extract-cover <path> [options]
```

| Option | Description |
|--------|-------------|
| `--output <file>` | Output file path (default: cover.jpg in same folder) |

**Example:**
```bash
MusicTagger extract-cover "C:\Music\Album\01 Track.flac"
MusicTagger extract-cover "C:\Music\Album\01 Track.flac" --output "D:\covers\album.jpg"
```

---

### cleanup

Remove junk files and folders.

```bash
MusicTagger cleanup <path> [options]
```

| Option | Description |
|--------|-------------|
| `--recursive` | Clean subfolders |
| `--dry-run` | Preview changes without deleting |

**Removes:**
- Files: `desktop.ini`, `Thumbs.db`, `.DS_Store`, `*.log`, `*.m3u`, `*.m3u8`, `*.pls`, `*.cue`, `*.nfo`, `*.txt`, `*.url`, `*.sfv`, `AlbumArt_*.jpg`, `AlbumArtSmall.jpg`
- Folders: `.Thumbnails`, `@eaDir`, `.AppleDouble`, `__MACOSX`

**Example:**
```bash
MusicTagger cleanup "C:\Music\Album" --dry-run
MusicTagger cleanup "C:\Music" --recursive
```

---

### flatten

Flatten nested artist subfolders to a single level.

```bash
MusicTagger flatten <path> [options]
```

| Option | Description |
|--------|-------------|
| `--dry-run` | Preview changes without moving |

**Example:**
```bash
MusicTagger flatten "C:\Music\Deep Purple" --dry-run
MusicTagger flatten "C:\Music\Deep Purple"
```

---

### normalize

Normalize album folder structure (move all audio files to album root, remove empty subfolders).

```bash
MusicTagger normalize <path> [options]
```

| Option | Description |
|--------|-------------|
| `--dry-run` | Preview changes without moving |

**Example:**
```bash
MusicTagger normalize "C:\Music\Album" --dry-run
MusicTagger normalize "C:\Music\Album"
```

---

### fetch-lyrics

Fetch and embed lyrics from online sources (LRCLIB, Musixmatch).

```bash
MusicTagger fetch-lyrics <path> [options]
```

| Option | Description |
|--------|-------------|
| `--force` | Overwrite existing lyrics (default: skip files with lyrics) |
| `--dry-run` | Preview what would be fetched without writing |

**Sources:** Tries LRCLIB first (free, no API key), falls back to Musixmatch (requires `MUSIXMATCH_API_KEY` env var)

**Example:**
```bash
MusicTagger fetch-lyrics "C:\Music\Album" --dry-run
MusicTagger fetch-lyrics "C:\Music\Album"
MusicTagger fetch-lyrics "C:\Music\Album" --force
```

---

## Typical Workflow

```bash
# 1. Clean up junk files
MusicTagger cleanup "C:\Music\Artist\Album" --dry-run
MusicTagger cleanup "C:\Music\Artist\Album"

# 2. Auto-tag using MusicBrainz
MusicTagger autotag "C:\Music\Artist\Album"

# 3. Download cover art from Cover Art Archive
MusicTagger download-art "C:\Music\Artist\Album"

# 4. Fetch lyrics
MusicTagger fetch-lyrics "C:\Music\Artist\Album"

# 5. Rename tracks to standard format
MusicTagger rename-tracks "C:\Music\Artist\Album" --dry-run
MusicTagger rename-tracks "C:\Music\Artist\Album"

# 6. Rename album folder
MusicTagger rename-folder "C:\Music\Artist\Album" --dry-run
MusicTagger rename-folder "C:\Music\Artist\Album"
```

## Supported Formats

- FLAC (`.flac`)
- MP3 (`.mp3`)

## Requirements

- .NET 10 SDK
- Windows (for image processing features)

## Running Tests

```bash
dotnet test
```

The test suite includes 180+ unit tests covering:
- Model classes (TrackInfo, AlbumInfo)
- TagService (file detection, audio file enumeration, lyrics read/write)
- CleanupService (junk file/folder detection and removal)
- FileOrganizer (flatten, normalize operations)
- CoverArtService (image validation, local art detection)
- LyricsService, LrclibService, MusixmatchService
- MusicBrainzService and CoverArtArchiveService
- DiscogsService and DiscogsArtService
- FreeDbService (offline FreeDB database)
- Multi-disc album detection

## Dependencies

- [TagLibSharp](https://github.com/mono/taglib-sharp) - Audio tag manipulation
- [MetaBrainz.MusicBrainz](https://github.com/Zastai/MetaBrainz.MusicBrainz) - MusicBrainz API
- [MetaBrainz.MusicBrainz.CoverArt](https://github.com/Zastai/MetaBrainz.MusicBrainz.CoverArt) - Cover Art Archive API
- [ParkSquare.Discogs](https://www.nuget.org/packages/ParkSquare.Discogs) - Discogs API
- [System.CommandLine](https://github.com/dotnet/command-line-api) - CLI parsing

## Cover Art Sources

The `process-all` command tries these sources in order:

1. **Discogs** (primary source - searches Discogs API)
2. **Cover Art Archive** (requires MusicBrainz Release ID)
3. **iTunes** (searches iTunes API)
4. **Deezer** (searches Deezer API)
5. **Local files** (folder.jpg, cover.jpg, album.jpg)

All images are validated for minimum 500x500 size and resized to 500px max dimension.

## Lyrics Sources

The `fetch-lyrics` and `process-all` commands try these sources in order:

1. **LRCLIB** (primary - free, no API key required, returns full lyrics)
2. **Musixmatch** (requires `MUSIXMATCH_API_KEY` environment variable)

To enable Musixmatch:
```bash
set MUSIXMATCH_API_KEY=your_api_key_here
```

Note: Musixmatch free tier returns partial lyrics (30%). Full lyrics require a commercial license.
