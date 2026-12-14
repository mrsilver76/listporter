/*
 * ListPorter - Upload standard or extended .m3u playlist files to Plex Media Server.
 * Copyright (C) 2020 Richard Lawrence
 * 
 * This program is free software; you can redistribute it and/or
 * modify it under the terms of the GNU General Public License
 * as published by the Free Software Foundation; either version 2
 * of the License, or (at your option) any later version.
 * 
 * This program is distributed in the hope that it will be useful,
 * but WITHOUT ANY WARRANTY; without even the implied warranty of
 * MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the
 * GNU General Public License for more details.
 * 
 * You should have received a copy of the GNU General Public License
 * along with this program; if not, see
 * < https://www.gnu.org/licenses/>.
 */

using System.Text;

namespace ListPorter
{
    /// <summary>
    /// Matches playlist entries to Plex tracks and syncs each playlist: create, update, skip or mirror.
    /// </summary>
    internal sealed class PlexService
    {

        /// <summary>Total number of import errors</summary>
        public static int TotalImportErrors { get; set; }

        /// <summary>Total number of tracks matched by the fallback (duration and title) instead of by path</summary>
        public static int TotalFallbackMatches { get; set; }

        /// <summary>Total number of failures (a clear, delete or whole playlist that did not work)</summary>
        public static int TotalFailures { get; set; }

        /// <summary>Total number of playlists created</summary>
        public static int TotalPlaylistsCreated { get; set; }

        /// <summary>Total number of playlists updated</summary>
        public static int TotalPlaylistsUpdated { get; set; }

        /// <summary>Total number of playlists deleted</summary>
        public static int TotalPlaylistsDeleted { get; set; }

        /// <summary>Total number of playlists skipped</summary>
        public static int TotalPlaylistsSkipped { get; set; }

        /// <summary>Total number of playlist files skipped because an earlier file had the same title</summary>
        public static int TotalDuplicateTitlesSkipped { get; set; }

        /// <summary>List of processed playlist titles</summary>
        private static HashSet<string> ProcessedPlaylistTitles { get; set; } = new(StringComparer.OrdinalIgnoreCase);
        /// <summary>Fuzzy paths for matching against the Plex library</summary>
        private static readonly Dictionary<string, long> _fuzzyPathMap = [];
        /// <summary>Characters used as path separators</summary>
        private static readonly char[] PathSeparators =['/', '\\'];

        /// <summary>
        /// Processes the given playlist file by syncing it with Plex, creating or updating the playlist as needed.
        /// </summary>
        /// <param name="m3uFilePath">The full path to the m3u file to process.</param>
        public static void ProcessPlaylist(string m3uFilePath)
        {
            bool wasCreated = false;

            // Load the m3u playlist into the importedPlaylist

            bool result = PlaylistImporter.LoadM3UPlaylist(m3uFilePath);
            if (result == false)
            {
                // Even though it failed, we add this to processed list. This is so that
                // using --mirror doesn't delete it
                ProcessedPlaylistTitles.Add(PlaylistImporter.ImportedPlaylistTitle); 
                return;
            }

            // An earlier file in this run already used this title. Annoyingly Plex can't tell which
            // playlist came from which file, so skip this one rather than overwrite the first.

            if (ProcessedPlaylistTitles.Contains(PlaylistImporter.ImportedPlaylistTitle))
            {
                Logger.Write($"Skipping '{m3uFilePath}' because an earlier file already used the playlist title '{PlaylistImporter.ImportedPlaylistTitle}'.");
                TotalDuplicateTitlesSkipped++;
                TotalPlaylistsSkipped++;
                return;
            }

            // At least one file has loaded, so it is now safe to delete everything for --delete.
            // This does nothing after the first call, or when --delete isn't set.
            PlexClient.DeleteAllPlaylists();

            // Try to find the Plex playlist by name

            long ratingKey = GetRatingKeyFromPlaylistName(PlaylistImporter.ImportedPlaylistTitle);

            if (ratingKey == -1)
            {
                // If the playlist does not exist in Plex, create it
                ratingKey = PlexClient.CreatePlexPlaylist(PlaylistImporter.ImportedPlaylistTitle);
                Logger.Write($"Created playlist on Plex: {PlaylistImporter.ImportedPlaylistTitle}");
                wasCreated = true;
            }
            else
            {
                // Check if the content is identical to avoid unnecessary updates
                if (PlexClient.IsPlaylistContentIdentical(ratingKey))
                {
                    Logger.Write($"Playlist already up-to-date: {PlaylistImporter.ImportedPlaylistTitle}");
                    ProcessedPlaylistTitles.Add(PlaylistImporter.ImportedPlaylistTitle);
                    TotalPlaylistsSkipped++;
                    return;
                }
                // Content isn't identical, so easiest approach is to just remove everything
                // already there and then add it again
                if (!PlexClient.DeleteAllItemsInPlaylist(ratingKey))
                {
                    Logger.Write($"Skipping update of playlist '{PlaylistImporter.ImportedPlaylistTitle}' because clearing its existing items failed.");
                    TotalFailures++;
                    // Even though it failed, we add this to processed list. This is so that
                    // using --mirror doesn't delete it
                    ProcessedPlaylistTitles.Add(PlaylistImporter.ImportedPlaylistTitle); 
                    return;
                }
            }

            // Update the playlist content on Plex

            if (wasCreated)
                Logger.Write($"Adding {GrammarHelper.Pluralise(Globals.ImportedPlaylist.Count, "item", "items")} to playlist: {PlaylistImporter.ImportedPlaylistTitle}");
            else
                Logger.Write($"Updating {GrammarHelper.Pluralise(Globals.ImportedPlaylist.Count, "item", "items")} in playlist: {PlaylistImporter.ImportedPlaylistTitle}");

            PlexClient.AddTracksToPlaylist(ratingKey);
            ProcessedPlaylistTitles.Add(PlaylistImporter.ImportedPlaylistTitle);
            if (wasCreated)
                TotalPlaylistsCreated++;
            else
                TotalPlaylistsUpdated++;
        }

        /// <summary>
        /// Loops through all playlists that have been processed and deletes any on Plex that are not found in the uploaded list.
        /// </summary>
        public static void MirrorPlaylists()
        {
            Logger.Write("Mirroring playlists on Plex.");
            foreach (var plex in Globals.PlexPlaylistList)
            {
                if (!ProcessedPlaylistTitles.Contains(plex.PlaylistTitle))
                {
                    Logger.Write($"Not found in uploaded list. Deleting: {plex.PlaylistTitle}");
                    PlexClient.DeletePlaylist(plex.RatingKey);
                }
            }
        }

        /// <summary>
        /// Builds a fuzzy path map for Plex library tracks, allowing for fast case-insensitive matching of
        /// the last three parts of a file path - which is typically artist/album/song.
        /// </summary>
        /// <returns>true if the map was built (or fuzzy matching is disabled), false if tracks conflict</returns>
        public static bool BuildFuzzyPathMap()
        {
            if (!Globals.UseFuzzyMatching)
            {
                Logger.Write("Fuzzy path matching is disabled.");
                return true;
            }

            Logger.Write("Building fuzzy path map...");

            int fuzzyConflictCount = 0;
            _fuzzyPathMap.Clear();

            foreach (var track in Globals.PlexTrackList)
            {
                var parts = track.FilePath.Split(PathSeparators, StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length < 3)
                {
                    Logger.Write($"Skipping track with insufficient path parts: {track.FilePath}", true);
                    continue;
                }

                string key = string.Join("|", parts[^3..]).ToLowerInvariant();

                // Check if the key already exists in the map
                if (_fuzzyPathMap.TryGetValue(key, out var existingKey))
                {
                    // If the existing key is different, we have a conflict
                    if (existingKey != track.RatingKey)
                    {
                        // Reverse lookup to get the original file path
                        var existingTrack = Globals.PlexTrackList.FirstOrDefault(t => t.RatingKey == existingKey);
                        string existingPath = "(unknown path)";
                        if (existingTrack != null)
                            existingPath = existingTrack.FilePath;

                        Logger.Write($"Fuzzy match conflict: key [{key}] maps to multiple tracks:" +
                                     $"\n  Existing: {existingPath} (RatingKey {existingKey})" +
                                     $"\n  Current : {track.FilePath} (RatingKey {track.RatingKey})");
                        fuzzyConflictCount++;
                        continue;
                    }
                    // The existing key is the same, so it's not an issue - but a bit odd
                    Logger.Write($"Fuzzy match issue: key [{key}] maps twice to same ratingKey ({existingKey})", true);
                    continue;
                }
                else
                    _fuzzyPathMap[key] = track.RatingKey;
            }

            if (fuzzyConflictCount > 0)
            {
                ConsoleOutput.DisplayFuzzyMatchConflicts(fuzzyConflictCount);
                return false;
            }

            // If we are here then we have built the map successfully
            Logger.Write($"Fuzzy path map built with {_fuzzyPathMap.Count} entries", true);
            return true;
        }

        /// <summary>
        /// Finds the Plex `ratingKey` of a track by matching a file path with the entries 
        /// in Globals.PlexTrackList. Matches are case-insensitive. If an exact match
        /// is not found then fuzzy matching is attempted by taking the last three parts of the file path.
        /// This only happens if Globals.UseFuzzyMatching is true, which is the default unless
        /// file path rewriting options are used (e.g., --find, --replace, --unix, --windows).
        /// </summary>
        /// <param name="filePath">The full file path to search for.</param>
        /// <returns>The ratingKey of the matching track, or -1 if no match is found.</returns>
        public static long GetRatingKeyFromFilePath(string filePath)
        {
            // First just try to find an exact (case-insensitive) match in the Globals.PlexTrackList

            var match = Globals.PlexTrackList.FirstOrDefault(track =>
                string.Equals(track.FilePath, filePath, StringComparison.OrdinalIgnoreCase));

            // We found a match!
            if (match != null)
                return match.RatingKey;

            // If we aren't using fuzzy matching then return -1 as we cannot find the track
            if (!Globals.UseFuzzyMatching)
                return -1;

            // If we reach here, we will try fuzzy matching

            var parts = filePath.Split(PathSeparators, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length < 3)
            {
                Logger.Write($"Fuzzy match skipped: path too short: {filePath}", true);
                return -1;
            }

            string fuzzyKey = string.Join("|", parts[^3..]).ToLowerInvariant();
            if (Globals.VerboseMode)
                Logger.Write($"Attempting fuzzy match on: {fuzzyKey}", true);

            if (_fuzzyPathMap.TryGetValue(fuzzyKey, out var ratingKey))
                return ratingKey;

            // Found no match whatsoever
            return -1;
        }

        /// <summary>
        /// Reduces text to lowercase letters and digits, so that case, accents, spaces and punctuation are ignored
        /// when comparing titles and artists. "&amp;" and "&" are treated as "and".
        /// </summary>
        /// <param name="text">The text to reduce.</param>
        /// <returns>The text in lowercase with everything except letters and digits removed.</returns>
        public static string NormaliseForMatching(string text)
        {
            // Some playlists write "&" as the HTML entity "&amp;". Treat "&" as "and" so that "Kool & The Gang" matches "Kool and the Gang"
            string withAnd = text.Replace("&amp;", "&", StringComparison.OrdinalIgnoreCase).Replace("&", " and ", StringComparison.Ordinal);

            // Decompose accented characters, so the accents become separate marks that are dropped below as non-letters
            var builder = new StringBuilder(withAnd.Length);
            foreach (char c in withAnd.Normalize(NormalizationForm.FormD))
                if (char.IsLetterOrDigit(c))
                    builder.Append(char.ToLowerInvariant(c));

            return builder.ToString();
        }

        /// <summary>
        /// Finds the Plex `ratingKey` of a track from the duration and text of a playlist's #EXTINF line.
        /// The first attempt matches a Plex track whose duration is within one second and whose title and artist
        /// (or album artist) make up the text, in either order. Playlists differ on the order: iTunes, for example,
        /// writes "Title - Artist". If that finds nothing, a second, least strict attempt matches on the duration
        /// (within one second) and the title alone, ignoring the artist. The title can be either side of any " - "
        /// in the text, or the whole text if it has no " - ". If an attempt matches several Plex tracks, the one
        /// with the largest ratingKey is used.
        /// </summary>
        /// <param name="duration">The duration from the #EXTINF line, in seconds. Zero or less means unknown.</param>
        /// <param name="text">The text from the #EXTINF line after the comma.</param>
        /// <returns>The ratingKey of the matching track, or -1 if there is no match.</returns>
        public static long GetRatingKeyFromExtInf(int duration, string text)
        {
            if (duration <= 0)
                return -1;

            string normalisedText = NormaliseForMatching(text);
            if (normalisedText.Length == 0)
                return -1;

            List<Globals.TrackInfo> matches = [];

            foreach (var track in Globals.PlexTrackList)
            {
                if (Math.Abs(track.Duration - duration) > 1 || track.NormalisedTitle.Length == 0)
                    continue;

                bool isArtistMatch = normalisedText == track.NormalisedTitle + track.NormalisedArtist ||
                                     normalisedText == track.NormalisedArtist + track.NormalisedTitle;
                bool isAlbumArtistMatch = normalisedText == track.NormalisedTitle + track.NormalisedAlbumArtist ||
                                          normalisedText == track.NormalisedAlbumArtist + track.NormalisedTitle;

                if (!isArtistMatch && !isAlbumArtistMatch)
                    continue;

                // The same track can be listed twice, which doesn't make it ambiguous
                if (!matches.Any(m => m.RatingKey == track.RatingKey))
                    matches.Add(track);
            }

            // Second attempt, the least strict: the duration and the title only. The artist is not checked.
            // The text is "Title - Artist" or "Artist - Title", so each side of every " - " is a candidate title
            bool isTitleOnly = false;
            if (matches.Count == 0)
            {
                isTitleOnly = true;
                List<string> titleCandidates = [];
                int separatorIndex = text.IndexOf(" - ", StringComparison.Ordinal);
                while (separatorIndex >= 0)
                {
                    titleCandidates.Add(NormaliseForMatching(text[..separatorIndex]));
                    titleCandidates.Add(NormaliseForMatching(text[(separatorIndex + 3)..]));
                    separatorIndex = text.IndexOf(" - ", separatorIndex + 1, StringComparison.Ordinal);
                }

                if (titleCandidates.Count == 0)
                    titleCandidates.Add(normalisedText);

                foreach (var track in Globals.PlexTrackList)
                {
                    if (Math.Abs(track.Duration - duration) > 1 || track.NormalisedTitle.Length == 0)
                        continue;

                    if (!titleCandidates.Contains(track.NormalisedTitle))
                        continue;

                    if (!matches.Any(m => m.RatingKey == track.RatingKey))
                        matches.Add(track);
                }
            }

            if (matches.Count == 0)
                return -1;

            // If several tracks fit, the largest ratingKey is the most recently added, which is likely to be the newest version
            Globals.TrackInfo best = matches[0];
            foreach (var match in matches)
                if (match.RatingKey > best.RatingKey)
                    best = match;

            string matchType = "Fallback match";
            if (isTitleOnly)
                matchType = "Fallback match (title only, artist not checked, least strict)";

            if (matches.Count > 1)
                Logger.Write($"{matchType}: '{text}' ({duration}s) matched {best.FilePath} (ratingKey: {best.RatingKey}), the largest of {matches.Count} Plex tracks that fit", true);
            else
                Logger.Write($"{matchType}: '{text}' ({duration}s) matched {best.FilePath} (ratingKey: {best.RatingKey})", true);

            TotalFallbackMatches++;
            return best.RatingKey;
        }

        /// <summary>
        /// Retrieves the ratingKey of a playlist by its name from Globals.PlexPlaylistList.
        /// Matching is case-insensitive.
        /// </summary>
        /// <param name="playlistName">The name of the playlist to locate.</param>
        /// <returns>
        /// The ratingKey of the matching playlist, or -1 if no matching playlist is found.
        /// </returns>
        public static long GetRatingKeyFromPlaylistName(string playlistName)
        {
            var match = Globals.PlexPlaylistList
                .FirstOrDefault(playlist => string.Equals(playlist.PlaylistTitle, playlistName, StringComparison.OrdinalIgnoreCase));

            return match?.RatingKey ?? -1;
        }
    }
}
