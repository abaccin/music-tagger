using System.CommandLine;
using MusicTagger.Services;

namespace MusicTagger.Commands;

public static class ProcessAllCommand
{

    public static Command Create()
    {
        var pathArg = new Argument<string>("path") { Description = "Path to album or artist folder" };
        var artistOption = new Option<string?>("--artist") { Description = "Artist name hint for matching" };
        var dryRunOption = new Option<bool>("--dry-run") { Description = "Preview changes without making them", DefaultValueFactory = _ => false };
        var skipAutotagOption = new Option<bool>("--skip-autotag") { Description = "Skip auto-tagging", DefaultValueFactory = _ => false };
        var skipLyricsOption = new Option<bool>("--skip-lyrics") { Description = "Skip lyrics fetching", DefaultValueFactory = _ => false };
        var noReportOption = new Option<bool>("--no-report") { Description = "Skip HTML report generation", DefaultValueFactory = _ => false };

        var command = new Command("process-all", "Run full processing: cleanup, autotag, download-art, rename-tracks, rename-folder");
        command.Arguments.Add(pathArg);
        command.Options.Add(artistOption);
        command.Options.Add(dryRunOption);
        command.Options.Add(skipAutotagOption);
        command.Options.Add(skipLyricsOption);
        command.Options.Add(noReportOption);

        command.SetAction(async parseResult =>
        {
            var path = parseResult.GetValue(pathArg)!;
            var artist = parseResult.GetValue(artistOption);
            var dryRun = parseResult.GetValue(dryRunOption);
            var skipAutotag = parseResult.GetValue(skipAutotagOption);
            var skipLyrics = parseResult.GetValue(skipLyricsOption);
            var noReport = parseResult.GetValue(noReportOption);

            var fullPath = Path.GetFullPath(path);

            if (!Directory.Exists(fullPath))
            {
                ConsoleUI.WriteError($"Folder not found: {path}", 0);
                return 1;
            }

            if (dryRun)
            {
                ConsoleUI.WriteDryRunBanner();
            }

            var tagService = new TagService();
            var folderDetector = new FolderDetector(tagService);
            var folderType = folderDetector.DetectFolderType(fullPath);
            var report = new ReportGenerator();

            ConsoleUI.WriteFolderType(folderType.ToString());

            var albumFolders = folderDetector.GetAlbumFolders(fullPath).ToList();

            if (albumFolders.Count == 0)
            {
                ConsoleUI.WriteWarning("No album folders found with audio files", 0);
                return 1;
            }

            ConsoleUI.WriteAlbumCount(albumFolders.Count);
            foreach (var folder in albumFolders)
            {
                ConsoleUI.WriteListItem(Path.GetFileName(folder));
            }

            var successCount = 0;
            var failCount = 0;

            foreach (var albumFolder in albumFolders)
            {
                ConsoleUI.WriteAlbumHeader(Path.GetFileName(albumFolder));

                try
                {
                    await ProcessSingleAlbum(albumFolder, artist, dryRun, skipAutotag, skipLyrics, report);
                    successCount++;
                }
                catch (Exception ex)
                {
                    ConsoleUI.WriteError(ex.Message);
                    report.LogOperation("Error", ex.Message, OperationStatus.Error);
                    failCount++;
                }
            }

            ConsoleUI.WriteSummary(successCount, failCount);

            // Generate HTML report
            if (!noReport && !dryRun)
            {
                var reportPath = report.GenerateReport(fullPath);
                ConsoleUI.WriteInfo($"📄 Report saved: {reportPath}");
            }

            return failCount > 0 ? 1 : 0;
        });

        return command;
    }

    private static async Task ProcessSingleAlbum(string albumPath, string? artist, bool dryRun, bool skipAutotag, bool skipLyrics, ReportGenerator report)
    {
        var tagService = new TagService();
        var cleanupService = new CleanupService();
        var coverArtService = new CoverArtService(tagService);
        var fileOrganizer = new FileOrganizer(tagService);
        var folderDetector = new FolderDetector(tagService);

        // Detect if this is a multi-disc album
        var folderType = folderDetector.DetectFolderType(albumPath);
        var isMultiDisc = folderType == FolderType.MultiDiscAlbum;
        var discFolders = isMultiDisc ? folderDetector.GetDiscFolders(albumPath) : [];
        var totalDiscs = (uint)discFolders.Count;

        // Get initial album info for report
        var files = tagService.GetAudioFiles(albumPath, recursive: isMultiDisc).ToList();
        var firstTrack = files.Count > 0 ? tagService.ReadTags(files[0]) : null;
        var albumName = firstTrack?.Album ?? Path.GetFileName(albumPath);
        var artistName = artist ?? firstTrack?.AlbumArtist ?? firstTrack?.Artist ?? "Unknown Artist";
        
        // Extract year from folder name
        int? yearHint = null;
        var folderName = Path.GetFileName(albumPath);
        var yearMatch = System.Text.RegularExpressions.Regex.Match(folderName, @"^(\d{4})\s");
        if (yearMatch.Success && int.TryParse(yearMatch.Groups[1].Value, out var parsedYear))
        {
            yearHint = parsedYear;
        }

        // Start album in report
        report.StartAlbum(albumPath, artistName, albumName, yearHint);

        if (isMultiDisc)
        {
            ConsoleUI.WriteInfo($"Multi-disc album detected ({totalDiscs} discs)");
            report.LogOperation("Detection", $"Multi-disc album ({totalDiscs} discs)", OperationStatus.Info);
        }

        // Step 1: Cleanup
        ConsoleUI.WriteStep(1, "Cleanup junk files/folders");
        cleanupService.CleanupFolder(albumPath, recursive: true, dryRun);
        report.LogOperation("Cleanup", "Removed junk files/folders", OperationStatus.Success);

        // Step 1b: Rename disc folders if multi-disc
        if (isMultiDisc && discFolders.Count > 0)
        {
            ConsoleUI.WriteInfo("Renaming disc folders...");
            var renamedPaths = fileOrganizer.RenameDiscFolders(albumPath, discFolders, dryRun);
            // Update disc folders with new paths
            discFolders = renamedPaths.Select((p, i) => (p, i + 1)).ToList();
            report.LogOperation("Cleanup", $"Renamed {discFolders.Count} disc folders", OperationStatus.Success);
        }

        // Step 2: AutoTag (if not skipped)
        if (!skipAutotag)
        {
            ConsoleUI.WriteStep(2, "Auto-tag using Discogs/MusicBrainz");

            // Re-get audio files in case paths changed
            files = tagService.GetAudioFiles(albumPath, recursive: isMultiDisc).ToList();
            if (files.Count == 0)
            {
                ConsoleUI.WriteSkip("No audio files found");
                report.LogOperation("Auto-tag", "No audio files found", OperationStatus.Warning);
            }
            else if (!dryRun)
            {
                firstTrack = tagService.ReadTags(files[0]);
                albumName = !string.IsNullOrEmpty(firstTrack.Album) ? firstTrack.Album : Path.GetFileName(albumPath);
                artistName = artist ?? firstTrack.AlbumArtist ?? firstTrack.Artist ?? artistName;

                // Check if this is a concert/bootleg date format (YYYY-MM-DD)
                var concertDateMatch = System.Text.RegularExpressions.Regex.Match(folderName, @"^(\d{4})-(\d{2})-(\d{2})\s");
                var isLiveRecording = concertDateMatch.Success;
                
                if (isLiveRecording)
                {
                    ConsoleUI.WriteInfo($"Detected live/bootleg recording ({concertDateMatch.Value.Trim()}) - skipping auto-tag");
                    report.LogOperation("Auto-tag", "Live/bootleg recording - skipped", OperationStatus.Info);
                }
                else
                {
                    // Re-extract year hint in case folder name changed
                    yearMatch = System.Text.RegularExpressions.Regex.Match(folderName, @"^(\d{4})\s");
                    if (yearMatch.Success && int.TryParse(yearMatch.Groups[1].Value, out parsedYear))
                    {
                        yearHint = parsedYear;
                    }

                    ConsoleUI.WriteFound($"Searching: \"{albumName}\" by \"{artistName}\"{(yearHint.HasValue ? $" (year hint: {yearHint})" : "")}");

                    Models.AlbumInfo? discogsAlbum = null;
                    Models.AlbumInfo? mbAlbum = null;

                    // Try Discogs first (primary source)
                    if (!string.IsNullOrEmpty(artistName))
                    {
                    ConsoleUI.WriteInfo("Trying Discogs...");
                    using var discogsService = new DiscogsService();
                    var discogsResult = await discogsService.FindBestMatchAsync(artistName, albumName, yearHint);

                    if (discogsResult != null)
                    {
                        var (release, master) = discogsResult.Value;
                        var masterYear = master?.Year ?? 0;
                        discogsAlbum = discogsService.MapReleaseToAlbum(release, albumPath, masterYear);
                        var displayYear = masterYear > 0 ? masterYear : release.Year;
                        ConsoleUI.WriteSuccess($"Discogs: {release.Title} ({displayYear})");
                    }
                }

                // Also check MusicBrainz for comparison
                ConsoleUI.WriteInfo("Trying MusicBrainz...");
                using var mbService = new MusicBrainzService();
                var mbResults = await mbService.SearchReleaseAsync(albumName, artistName);

                if (mbResults.Count > 0)
                {
                    var bestMatch = mbResults[0].Item;
                    var release = await mbService.GetReleaseAsync(bestMatch.Id);
                    if (release != null)
                    {
                        var potentialAlbum = mbService.MapReleaseToAlbum(release, albumPath);
                        
                        // Reject suspicious MusicBrainz results:
                        // - Year = 0 (invalid/unknown year)
                        // - Album name contains date patterns that don't match folder
                        var isValidResult = true;
                        if (potentialAlbum.Year == 0)
                        {
                            ConsoleUI.WriteInfo($"MusicBrainz: Rejected (year=0) - {bestMatch.Title}");
                            isValidResult = false;
                        }
                        else if (System.Text.RegularExpressions.Regex.IsMatch(potentialAlbum.Name, @"^\d{4}-\d{2}-\d{2}"))
                        {
                            // Album name starts with date format - likely a bootleg mismatch
                            ConsoleUI.WriteInfo($"MusicBrainz: Rejected (bootleg date format) - {bestMatch.Title}");
                            isValidResult = false;
                        }
                        
                        if (isValidResult)
                        {
                            mbAlbum = potentialAlbum;
                            ConsoleUI.WriteSuccess($"MusicBrainz: {bestMatch.Title} ({mbAlbum.Year}) [Score: {mbResults[0].Score}%]");
                        }
                    }
                }

                // Compare sources and report
                var sourcesList = new List<(string name, Models.AlbumInfo? album)>
                {
                    ("Discogs", discogsAlbum),
                    ("MusicBrainz", mbAlbum)
                };
                var foundSources = sourcesList.Where(s => s.album != null).ToList();

                if (foundSources.Count >= 2)
                {
                    var allMatch = true;
                    for (var i = 1; i < foundSources.Count; i++)
                    {
                        if (!CompareAlbumInfo(foundSources[0].album!, foundSources[i].album!))
                        {
                            allMatch = false;
                            break;
                        }
                    }

                    if (!allMatch)
                    {
                        ConsoleUI.WriteWarning("[!] MISMATCH - Sources disagree, please verify:");
                        foreach (var (name, albumInfo) in foundSources)
                        {
                            ConsoleUI.WriteWarning($"    {name,-12} \"{albumInfo!.Name}\" ({albumInfo.Year}) by {albumInfo.Artist}");
                        }
                    }
                    else
                    {
                        ConsoleUI.WriteSuccess($"[OK] {foundSources.Count} sources agree");
                    }
                }

                // Fix year: If Discogs has year=0 but MusicBrainz has a valid year, use MusicBrainz year
                // This must be outside the comparison block to handle all cases
                if (discogsAlbum != null && mbAlbum != null)
                {
                    // When both sources exist, use the earliest non-zero year
                    if (discogsAlbum.Year != mbAlbum.Year)
                    {
                        var validYears = new[] { discogsAlbum.Year, mbAlbum.Year }.Where(y => y > 0).ToList();
                        if (validYears.Count > 0)
                        {
                            var earliestYear = validYears.Min();
                            if (discogsAlbum.Year != earliestYear)
                            {
                                discogsAlbum.Year = earliestYear;
                                ConsoleUI.WriteInfo($"  Using year from MusicBrainz: {earliestYear}");
                            }
                        }
                    }
                }
                else if (discogsAlbum != null && discogsAlbum.Year == 0)
                {
                    // Only Discogs found but year is 0 - can't fix without MusicBrainz
                    ConsoleUI.WriteWarning("  Discogs returned year=0, no fallback available");
                }

                // Use Discogs as primary, fall back to MusicBrainz
                var album = discogsAlbum ?? mbAlbum;
                var tagSource = discogsAlbum != null ? "Discogs" : "MusicBrainz";

                if (album != null)
                {
                    if (isMultiDisc)
                    {
                        // Tag each disc separately
                        foreach (var (discPath, discNumber) in discFolders)
                        {
                            var discFiles = tagService.GetAudioFiles(discPath, recursive: false)
                                .OrderBy(f => f).ToList();

                            for (var i = 0; i < discFiles.Count; i++)
                            {
                                var file = discFiles[i];
                                var trackNum = (uint)(i + 1);
                                var track = tagService.ReadTags(file);
                                track.Album = album.Name;
                                track.AlbumArtist = album.Artist;
                                track.Year = album.Year;
                                track.Genre = !string.IsNullOrEmpty(album.Genre) ? album.Genre : track.Genre;
                                track.TrackNumber = trackNum;
                                track.TrackCount = 0;
                                track.DiscNumber = (uint)discNumber;
                                track.DiscCount = totalDiscs;
                                track.MusicBrainzReleaseId = album.MusicBrainzReleaseId;
                                tagService.WriteTags(track);
                            }
                        }
                        ConsoleUI.WriteTagged($"Tagged {files.Count} tracks ({totalDiscs} discs) via {tagSource}");
                        report.LogOperation("Auto-tag", $"Tagged {files.Count} tracks ({totalDiscs} discs) via {tagSource}", OperationStatus.Success);
                    }
                    else
                    {
                        // Single disc - tag all files, clear disc info
                        var sortedFiles = files.OrderBy(f => f).ToList();

                        for (var i = 0; i < sortedFiles.Count; i++)
                        {
                            var file = sortedFiles[i];
                            var trackNum = (uint)(i + 1);
                            var track = tagService.ReadTags(file);
                            track.Album = album.Name;
                            track.AlbumArtist = album.Artist;
                            track.Year = album.Year;
                            track.Genre = !string.IsNullOrEmpty(album.Genre) ? album.Genre : track.Genre;
                            track.TrackNumber = trackNum;
                            track.TrackCount = 0;
                            track.DiscNumber = 0;
                            track.DiscCount = 0;
                            track.MusicBrainzReleaseId = album.MusicBrainzReleaseId;
                            tagService.WriteTags(track);
                        }
                        ConsoleUI.WriteTagged($"Tagged {sortedFiles.Count} tracks via {tagSource}");
                        report.LogOperation("Auto-tag", $"Tagged {sortedFiles.Count} tracks via {tagSource}", OperationStatus.Success);
                    }
                    
                    // Collect track list for report
                    var trackList = files.Select(f => Path.GetFileName(f)).OrderBy(n => n).ToList();
                    report.SetTracks(trackList);
                }
                else
                {
                    ConsoleUI.WriteWarning("No matches found on Discogs or MusicBrainz");
                    report.LogOperation("Auto-tag", "No matches found on Discogs or MusicBrainz", OperationStatus.Warning);
                }
                } // End of if (!isLiveRecording) block
            }
            else
            {
                // Check for live recording in dry-run mode too
                var dryRunConcertDateMatch = System.Text.RegularExpressions.Regex.Match(folderName, @"^(\d{4})-(\d{2})-(\d{2})\s");
                if (dryRunConcertDateMatch.Success)
                {
                    ConsoleUI.WriteInfo($"[DRY RUN] Detected live/bootleg recording ({dryRunConcertDateMatch.Value.Trim()}) - would skip auto-tag");
                }
                else
                {
                    ConsoleUI.WriteInfo("[DRY RUN] Would search Discogs/MusicBrainz and apply tags");
                }
            }
        }

        // Step 3: Download Art
        ConsoleUI.WriteStep(3, "Download/embed cover art");

        if (!dryRun)
        {
            // Check if this is a live recording - skip art download
            var artConcertDateMatch = System.Text.RegularExpressions.Regex.Match(folderName, @"^(\d{4})-(\d{2})-(\d{2})\s");
            if (artConcertDateMatch.Success)
            {
                ConsoleUI.WriteInfo("Live/bootleg recording - skipping art download (no official artwork)");
                report.LogOperation("Cover Art", "Live/bootleg recording - skipped", OperationStatus.Info);
            }
            else
            {
                var artProcessed = false;
                files = tagService.GetAudioFiles(albumPath, recursive: isMultiDisc).ToList();
            
                if (files.Count > 0)
                {
                    firstTrack = tagService.ReadTags(files[0]);
                    albumName = !string.IsNullOrEmpty(firstTrack.Album) ? firstTrack.Album : Path.GetFileName(albumPath);
                    artistName = firstTrack.AlbumArtist ?? firstTrack.Artist ?? "";
                    var releaseIdStr = firstTrack.MusicBrainzReleaseId;

                // Source 1: Cover Art Archive (best quality, curated front covers)
                if (!artProcessed && !string.IsNullOrEmpty(releaseIdStr) && Guid.TryParse(releaseIdStr, out var releaseId))
                {
                    ConsoleUI.WriteInfo("Trying Cover Art Archive...");
                    var caaService = new CoverArtArchiveService();
                    var result = await caaService.GetFrontCoverAsync(releaseId);

                    if (result != null)
                    {
                        var (imageData, mimeType) = result.Value;
                        if (coverArtService.ValidateImageSize(imageData, out var w, out var h))
                        {
                            coverArtService.ProcessCoverArt(albumPath, imageData, mimeType, recursive: isMultiDisc);
                            ConsoleUI.WriteImageInfo($"CAA: Downloaded & embedded ({w}x{h})");
                            report.LogOperation("Cover Art", $"Downloaded from Cover Art Archive ({w}x{h})", OperationStatus.Success);
                            report.SetCoverArt(imageData, "Cover Art Archive");
                            artProcessed = true;
                        }
                    }
                }

                // Source 2: iTunes (commercial, proper album art)
                if (!artProcessed && !string.IsNullOrEmpty(artistName))
                {
                    ConsoleUI.WriteInfo("Trying iTunes...");
                    var itunesService = new ITunesArtService();
                    var result = await itunesService.SearchAndDownloadAsync(artistName, albumName);

                    if (result != null)
                    {
                        var (imageData, mimeType, w, h) = result.Value;
                        coverArtService.ProcessCoverArt(albumPath, imageData, mimeType, recursive: isMultiDisc);
                        ConsoleUI.WriteImageInfo($"iTunes: Downloaded & embedded ({w}x{h})");
                        report.LogOperation("Cover Art", $"Downloaded from iTunes ({w}x{h})", OperationStatus.Success);
                        report.SetCoverArt(imageData, "iTunes");
                        artProcessed = true;
                    }
                }

                // Source 3: Deezer (commercial, proper album art)
                if (!artProcessed && !string.IsNullOrEmpty(artistName))
                {
                    ConsoleUI.WriteInfo("Trying Deezer...");
                    using var deezerService = new DeezerArtService();
                    var result = await deezerService.SearchAndDownloadAsync(artistName, albumName);

                    if (result != null)
                    {
                        var (imageData, mimeType, w, h) = result.Value;
                        coverArtService.ProcessCoverArt(albumPath, imageData, mimeType, recursive: isMultiDisc);
                        ConsoleUI.WriteImageInfo($"Deezer: Downloaded & embedded ({w}x{h})");
                        report.LogOperation("Cover Art", $"Downloaded from Deezer ({w}x{h})", OperationStatus.Success);
                        report.SetCoverArt(imageData, "Deezer");
                        artProcessed = true;
                    }
                }

                // Source 4: Discogs (fallback - may have disc photos instead of covers)
                if (!artProcessed && !string.IsNullOrEmpty(artistName))
                {
                    ConsoleUI.WriteInfo("Trying Discogs...");
                    using var discogsArtService = new DiscogsArtService();
                    var discogsResult = await discogsArtService.SearchAndDownloadAsync(artistName, albumName);

                    if (discogsResult != null)
                    {
                        var (imageData, mimeType, w, h) = discogsResult.Value;
                        coverArtService.ProcessCoverArt(albumPath, imageData, mimeType, recursive: isMultiDisc);
                        ConsoleUI.WriteImageInfo($"Discogs: Downloaded & embedded ({w}x{h})");
                        report.LogOperation("Cover Art", $"Downloaded from Discogs ({w}x{h})", OperationStatus.Success);
                        report.SetCoverArt(imageData, "Discogs");
                        artProcessed = true;
                    }
                }

                // Source 5: Local art files
                if (!artProcessed)
                {
                    var localArt = coverArtService.FindLocalCoverArt(albumPath);
                    if (localArt != null)
                    {
                        coverArtService.ProcessCoverArt(albumPath, localArt.Value.data, localArt.Value.mimeType, recursive: isMultiDisc);
                        ConsoleUI.WriteImageInfo("Local: Processed cover art");
                        report.LogOperation("Cover Art", "Used local cover art", OperationStatus.Success);
                        report.SetCoverArt(localArt.Value.data, "Local File");
                        artProcessed = true;
                    }
                }

                if (!artProcessed)
                {
                    ConsoleUI.WriteWarning("No cover art found from any source");
                    report.LogOperation("Cover Art", "No cover art found from any source", OperationStatus.Warning);
                }
            }
            } // End of else (not live recording)
        }
        else
        {
            ConsoleUI.WriteInfo("[DRY RUN] Would download/embed cover art");
        }

        // Step 4: Fetch Lyrics (if not skipped)
        if (!skipLyrics)
        {
            ConsoleUI.WriteStep(4, "Fetch lyrics");
            
            if (!dryRun)
            {
                files = tagService.GetAudioFiles(albumPath, recursive: isMultiDisc).ToList();
                
                if (files.Count > 0)
                {
                    using var lyricsService = new LyricsService();
                    var lyricsFound = 0;
                    var lyricsSkipped = 0;
                    var lyricsNotFound = 0;
                    
                    foreach (var file in files)
                    {
                        var track = tagService.ReadTags(file);
                        
                        // Skip if already has lyrics
                        if (track.HasLyrics)
                        {
                            lyricsSkipped++;
                            continue;
                        }
                        
                        if (string.IsNullOrEmpty(track.Title) || string.IsNullOrEmpty(track.Artist))
                        {
                            lyricsNotFound++;
                            continue;
                        }
                        
                        var durationSeconds = track.Duration.TotalSeconds > 0 ? (int?)track.Duration.TotalSeconds : null;
                        var result = await lyricsService.FetchLyricsAsync(track.Artist, track.Title, track.Album, durationSeconds);
                        
                        if (result != null && !result.IsInstrumental && !string.IsNullOrEmpty(result.Lyrics))
                        {
                            tagService.WriteLyrics(file, result.Lyrics);
                            lyricsFound++;
                        }
                        else
                        {
                            lyricsNotFound++;
                        }
                    }
                    
                    if (lyricsFound > 0 || lyricsSkipped > 0)
                    {
                        var msg = $"Lyrics: {lyricsFound} found";
                        if (lyricsSkipped > 0) msg += $", {lyricsSkipped} already had lyrics";
                        if (lyricsNotFound > 0) msg += $", {lyricsNotFound} not found";
                        ConsoleUI.WriteSuccess(msg);
                        report.LogOperation("Lyrics", msg, OperationStatus.Success);
                    }
                    else
                    {
                        ConsoleUI.WriteInfo($"Lyrics: {lyricsNotFound} tracks - no lyrics found");
                        report.LogOperation("Lyrics", "No lyrics found", OperationStatus.Info);
                    }
                }
            }
            else
            {
                ConsoleUI.WriteInfo("[DRY RUN] Would fetch and embed lyrics");
            }
        }

        // Step 5: Rename Tracks
        ConsoleUI.WriteStep(5, "Rename tracks to 'NN Title.ext'");
        fileOrganizer.RenameTracksInFolder(albumPath, recursive: isMultiDisc, dryRun);
        if (!dryRun)
        {
            report.LogOperation("Rename Tracks", "Renamed tracks to 'NN Title.ext' format", OperationStatus.Success);
        }

        // Step 6: Rename Folder
        ConsoleUI.WriteStep(6, "Rename folder to 'YYYY AlbumName'");
        fileOrganizer.RenameAlbumFolder(albumPath, recursive: isMultiDisc, dryRun);
        if (!dryRun)
        {
            report.LogOperation("Rename Folder", "Renamed folder to 'YYYY AlbumName' format", OperationStatus.Success);
        }
    }

    private static void TryLocalArt(CoverArtService coverArtService, string albumPath)
    {
        var localArt = coverArtService.FindLocalCoverArt(albumPath);
        if (localArt != null)
        {
            coverArtService.ProcessCoverArt(albumPath, localArt.Value.data, localArt.Value.mimeType);
            ConsoleUI.WriteImageInfo("Processed local cover art");
        }
        else
        {
            ConsoleUI.WriteWarning("No cover art found");
        }
    }

    /// <summary>
    /// Compare two AlbumInfo objects to check if they represent the same album
    /// </summary>
    private static bool CompareAlbumInfo(Models.AlbumInfo a, Models.AlbumInfo b)
    {
        // Normalize names for comparison
        var nameA = NormalizeForComparison(a.Name);
        var nameB = NormalizeForComparison(b.Name);
        var artistA = NormalizeForComparison(a.Artist);
        var artistB = NormalizeForComparison(b.Artist);

        // Check album name similarity
        var nameSimilar = nameA == nameB || 
                          nameA.Contains(nameB) || 
                          nameB.Contains(nameA) ||
                          CalculateWordOverlap(nameA, nameB) >= 0.6;

        // Check artist similarity
        var artistSimilar = artistA == artistB ||
                            artistA.Contains(artistB) ||
                            artistB.Contains(artistA) ||
                            CalculateWordOverlap(artistA, artistB) >= 0.5;

        // Check year (allow 1 year difference for different release dates)
        var yearSimilar = a.Year == 0 || b.Year == 0 || Math.Abs((int)a.Year - (int)b.Year) <= 1;

        return nameSimilar && artistSimilar && yearSimilar;
    }

    private static string NormalizeForComparison(string text)
    {
        if (string.IsNullOrEmpty(text)) return "";
        
        var normalized = new string(text
            .ToLowerInvariant()
            .Where(c => char.IsLetterOrDigit(c) || char.IsWhiteSpace(c))
            .ToArray());

        return string.Join(" ", normalized.Split(' ', StringSplitOptions.RemoveEmptyEntries));
    }

    private static double CalculateWordOverlap(string a, string b)
    {
        var wordsA = a.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var wordsB = b.Split(' ', StringSplitOptions.RemoveEmptyEntries);

        if (wordsA.Length == 0 || wordsB.Length == 0) return 0;

        var matchingWords = wordsA.Count(w => wordsB.Contains(w));
        return (double)matchingWords / Math.Max(wordsA.Length, wordsB.Length);
    }
}
