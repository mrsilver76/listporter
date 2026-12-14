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

using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Xml.Linq;

namespace ListPorter
{
    /// <summary>
    /// Sends requests to the Plex server and reads the replies: connectivity, tracks, playlists and library updates.
    /// The server details and token come from Globals.
    /// </summary>
    internal sealed class PlexClient
    {
        /// <summary>
        /// Reusable HTTP client for all requests to the Plex server.
        /// </summary>
        private static readonly HttpClient _httpClient = new(new HttpClientHandler
        {
            // Ignore SSL errors, otherwise we cannot connect to Plex if secure connections are required
            ServerCertificateCustomValidationCallback = (message, cert, chain, errors) => true
        });

        /// <summary>
        /// Sends an HTTP request to the Plex API and returns the response as a string.
        /// </summary>
        /// <param name="method">The HTTP method to use (e.g., GET, POST).</param>
        /// <param name="urlPath">The API endpoint path to send the request to.</param>
        /// <param name="body">Optional request body for POST or PUT requests.</param>
        /// <returns>The response content as a string.</returns>
        /// <exception cref="Exception">Thrown if the HTTP request fails.</exception>
        public static string GetHttpResponse(HttpMethod method, string urlPath, string? body = null)
        {
            // Construct the full URL
            string scheme = "http";
            if (Globals.UsingSecureConnection)
                scheme = "https";
            string fullUrl = $"{scheme}://{Globals.PlexHost}:{Globals.PlexPort}{urlPath}";

            // Create the HttpRequestMessage
            using var request = new HttpRequestMessage(method, fullUrl);
            request.Headers.Add("X-Plex-Token", Globals.PlexToken);

            // Add the body if needed
            if (!string.IsNullOrEmpty(body) && (method == HttpMethod.Post || method == HttpMethod.Put))
                request.Content = new StringContent(body, Encoding.UTF8, "application/json");

            if (Globals.VerboseMode)
                Logger.Write($"{method}: {fullUrl}", true);

            try
            {
                // Send the request synchronously
                using var response = _httpClient.Send(request);

                // Ensure the response is successful
                response.EnsureSuccessStatusCode();

                // Read and return the response content
                string responseText = response.Content.ReadAsStringAsync().GetAwaiter().GetResult();
                if (Globals.VerboseMode)
                    Logger.Write($"Received {responseText.Length} bytes sucessfully.", true);
                return responseText;
            }
            catch (Exception ex)
            {
                Logger.Write($"Error with request: {GetFullExceptionMessage(ex)}");
                throw;
            }
        }

        /// <summary>
        /// Fetches all audio tracks stored in the specified Plex library section and stores their details
        /// (ratingKey and file path) in the static list Globals.PlexTrackList.
        /// </summary>
        /// <returns>true if the tracks were fetched, false if Plex could not be queried</returns>
        public static bool FetchAndStoreTracks()
        {
            Logger.Write("Searching for audio tracks on Plex. This may take a while...");

            const int PageSize = 1000;  // >1000 will soon generate "400 Bad Request"
            int start = 0;

            while (true)
            {
                string urlPath = $"/library/sections/{Globals.PlexLibrary}/all?type=10&X-Plex-Container-Start={start}&X-Plex-Container-Size={PageSize}";
                string xml;

                try
                {
                    xml = GetHttpResponse(HttpMethod.Get, urlPath);
                }
                catch (Exception ex)
                {
                    Logger.Write($"Error: Unable to fetch tracks from Plex: {GetFullExceptionMessage(ex)}");
                    return false;
                }

                var container = XElement.Parse(xml);
                ExtractTracksFromContainer(container);

                bool hasSize = int.TryParse(container.Attribute("size")?.Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int size);
                bool hasTotalSize = int.TryParse(container.Attribute("totalSize")?.Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int totalSize);

                // If there is no next page or we've gone beyond totalSize then break out
                // of the loop
                if (!hasSize || !hasTotalSize)
                    break;

                // If the size is 0 or we've reached the end of the totalSize, break out of the loop
                if (size == 0 || start + size >= totalSize)
                    break;

                start += size;
            }

            Logger.Write($"Found {GrammarHelper.Pluralise(Globals.PlexTrackList.Count, "audio track", "audio tracks")} on Plex.");
            return true;
        }

        /// <summary>
        /// Extracts audio tracks from a given XML container element and adds them to the static list Globals.PlexTrackList.
        /// </summary>
        /// <param name="container">The XML element that holds the Track elements.</param>
        private static void ExtractTracksFromContainer(XElement container)
        {
            foreach (var track in container.Elements("Track"))
            {
                var media = track.Element("Media")?.Element("Part");
                // Normalise the file path to NFC, to match the playlist lines (see LoadM3UPlaylist).
                string? filePath = media?.Attribute("file")?.Value.Normalize(NormalizationForm.FormC);
                string? ratingKeyStr = track.Attribute("ratingKey")?.Value;

                bool isDeleted = media?.Attribute("deletedAt") != null;

                bool hasRatingKey = long.TryParse(ratingKeyStr, NumberStyles.Integer, CultureInfo.InvariantCulture, out long ratingKey);

                if (!hasRatingKey || ratingKey <= 0)
                {
                    Logger.Write($"Track skipped: missing/invalid ratingKey for: {filePath ?? "[unknown path]"}");
                    continue;
                }

                if (string.IsNullOrEmpty(filePath))
                {
                    Logger.Write($"Track skipped: missing file path for ratingKey {ratingKey}.");
                    continue;
                }

                if (isDeleted)
                    Logger.Write($"{filePath} (ratingKey: {ratingKey}) marked as deleted, adding anyway.", true);

                // Plex stores the duration in milliseconds. The artist is in originalTitle and the
                // album artist is in grandparentTitle. Any of them can be missing.
                bool hasDuration = long.TryParse(track.Attribute("duration")?.Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out long durationMilliseconds);
                int duration = 0;
                if (hasDuration && durationMilliseconds > 0)
                    duration = (int)Math.Round(durationMilliseconds / 1000.0);

                Globals.PlexTrackList.Add(new Globals.TrackInfo
                {
                    RatingKey = ratingKey,
                    FilePath = filePath,
                    Duration = duration,
                    NormalisedTitle = PlexService.NormaliseForMatching(track.Attribute("title")?.Value ?? ""),
                    NormalisedArtist = PlexService.NormaliseForMatching(track.Attribute("originalTitle")?.Value ?? ""),
                    NormalisedAlbumArtist = PlexService.NormaliseForMatching(track.Attribute("grandparentTitle")?.Value ?? "")
                });

                if (Globals.VerboseMode)
                    Logger.Write($"Found track: {filePath} (ratingKey: {ratingKey})", true);
            }
        }

        /// <summary>
        /// Fetches all playlists from the Plex server, filters them based on the current library, 
        /// and stores the details in the static list Globals.PlexPlaylistList.
        /// Only playlists with all tracks in the specified Plex library are included. Empty playlists are
        /// included, because they have no tracks from another library.
        /// </summary>
        /// <param name="logStatus">If true, logs the status of the operation to the console.</param>
        public static void FetchAndStorePlaylists(bool logStatus = false)
        {
            Globals.PlexPlaylistList.Clear();

            if (logStatus)
                Logger.Write("Fetching playlists from Plex...");

            string urlPath = "/playlists";
            string responseContent = GetHttpResponse(HttpMethod.Get, urlPath);
            int count = 0;

            var playlists = XElement.Parse(responseContent)
                                    .Elements("Playlist")
                                    .Where(x => x.Attribute("smart")?.Value == "0" && x.Attribute("playlistType")?.Value == "audio");

            foreach (var playlist in playlists)
            {
                string? ratingKeyStr = playlist.Attribute("ratingKey")?.Value;
                string? title = playlist.Attribute("title")?.Value;
                string? leafCountStr = playlist.Attribute("leafCount")?.Value;

                // Try parse numeric fields
                _ = long.TryParse(ratingKeyStr, NumberStyles.Integer, CultureInfo.InvariantCulture, out long ratingKey);
                bool hasTrackCount = long.TryParse(leafCountStr, NumberStyles.Integer, CultureInfo.InvariantCulture, out long trackCount);

                // Validation logic
                if (ratingKey <= 0)
                {
                    Logger.Write($"Skipping playlist (invalid ratingKey): title='{title ?? "Unknown"}', ratingKey='{ratingKeyStr ?? "null"}', trackCount='{leafCountStr ?? "null"}'", true);
                    continue;
                }

                if (string.IsNullOrEmpty(title))
                {
                    Logger.Write($"Skipping playlist (missing title): ratingKey='{ratingKey}', trackCount='{leafCountStr ?? "null"}'", true);
                    continue;
                }

                // Library check. An empty playlist has no tracks from other libraries, so it
                // passes without the extra request. If Plex gave no usable count, check its tracks.
                bool isEmpty = hasTrackCount && trackCount == 0;

                if (!isEmpty && !IsAllPlaylistContentInThisLibrary(ratingKey))
                {
                    Logger.Write($"Skipping playlist (contains tracks from other libraries): title='{title}', ratingKey='{ratingKey}'", true);
                    continue;
                }

                // If valid, add to list
                Logger.Write($"Found playlist: {title}", true);
                Globals.PlexPlaylistList.Add(new Globals.PlexPlaylist
                {
                    RatingKey = ratingKey,
                    PlaylistTitle = title,
                    TrackCount = trackCount
                });
                count++;
            }

            if (logStatus)
                Logger.Write($"Found {GrammarHelper.Pluralise(Globals.PlexPlaylistList.Count, "playlist", "playlists")} matching criteria in library ID {Globals.PlexLibrary}.");

            Logger.Write($"Found {GrammarHelper.Pluralise(count, "playlist", "playlists")} on Plex.", true);
        }

        /// <summary>
        /// Asks Plex to refresh the library, then polls the activities list until the refresh has finished.
        /// </summary>
        /// <returns>true if the library was updated (or no update was requested), false if the update request failed</returns>
        public static bool UpdatePlexLibrary()
        {
            if (!Globals.UpdateLibrary)
                return true;

            Logger.Write($"Requesting Plex updates library ID {Globals.PlexLibrary}...");

            try
            {
                string urlPath = $"/library/sections/{Globals.PlexLibrary}/refresh";
                GetHttpResponse(HttpMethod.Post, urlPath);
            }
            catch (Exception ex)
            {
                Logger.Write($"Error: Unable to update Plex library: {GetFullExceptionMessage(ex)}");
                return false;
            }

            // Now we need to wait for the library to finish updating. To do this, we're
            // going to poll /activities every 5 seconds until <Activity> no longer reports
            // a type containing either "refresh" or "update" twice in a row, because one scan can
            // finish just before another starts.

            var sw = Stopwatch.StartNew();
            int cleanHit = 0;
            bool waitingMessage = false;

            Logger.Write("Waiting for library to finish updating...");

            while (cleanHit < 2)
            {
                Thread.Sleep(5000);

                string response = GetHttpResponse(HttpMethod.Get, "/activities");
                var doc = XDocument.Parse(response);

                // Check if there is a current activity of type "library.update.section"
                bool active = doc.Descendants("Activity").Any(a => (string?)a.Attribute("type") == "library.update.section");

                if (active)
                    cleanHit = 0;
                else
                    cleanHit++;

                bool isTakingLong = sw.Elapsed.TotalSeconds > 60 && cleanHit < 2;

                // If it's taking longer than 1 minute then display something to the user so they
                // don't think the program has hung
                if (isTakingLong && !waitingMessage)
                {
                    Logger.Write("Status update after 1 minute: still waiting...");
                    waitingMessage = true;  // Set the flag to avoid repeating this message
                }
            }

            // Finally finished!

            Logger.Write($"Plex library ID {Globals.PlexLibrary} finished updating after {sw.Elapsed.TotalSeconds:F0} seconds.");
            return true;
        }

        /// <summary>
        /// Given an exception, this method will return a string containing the full message of the exception
        /// </summary>
        /// <param name="ex">The exception to describe.</param>
        /// <returns>The message of the exception and of its inner exceptions, separated by ' | '.</returns>
        public static string GetFullExceptionMessage(Exception ex)
        {
            List<string> messages = [];
            HashSet<string> seen = [];

            Exception? current = ex;
            while (current != null)
            {
                if (!string.IsNullOrWhiteSpace(current.Message) && seen.Add(current.Message))
                    messages.Add(current.Message);

                current = current.InnerException;
            }

            return string.Join(" | ", messages);
        }

        /// <summary>
        /// Creates a new Plex playlist with the specified title.
        /// </summary>
        /// <param name="title">The title for the new playlist.</param>
        /// <returns>The ratingKey of the new playlist.</returns>
        public static long CreatePlexPlaylist(string title)
        {
            string createPlaylistUrl = $"/playlists?uri=server://{Globals.MachineIdentifier}/com.plexapp.plugins.library/{Globals.PlexLibrary}&type=audio&smart=0&title={Uri.EscapeDataString(title)}";
            var response = GetHttpResponse(HttpMethod.Post, createPlaylistUrl);

            var doc = XDocument.Parse(response);
            var playlistElement = doc.Descendants("Playlist").FirstOrDefault();
            if (playlistElement != null && long.TryParse(playlistElement.Attribute("ratingKey")?.Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out long newRatingKey))
            {
                Logger.Write($"Playlist '{title}' created with ratingKey {newRatingKey}.", true);
                return newRatingKey;
            }

            Logger.Write($"Response XML: {doc}", true);
            throw new InvalidOperationException($"Plex did not return a ratingKey for the new playlist '{title}'. Response: {response}");
        }

        /// <summary>
        /// Adds tracks to a Plex playlist in batches, keeping each request URL within 1,024 characters.
        /// </summary>
        /// <param name="ratingKey">The ratingKey of the Plex playlist to add tracks to.</param>
        public static void AddTracksToPlaylist(long ratingKey)
        {
            if (Globals.ImportedPlaylist.Count == 0)
            {
                Console.WriteLine("No tracks to add to the playlist.");
                return;
            }

            List<long> trackRatingKeys = [.. Globals.ImportedPlaylist
                .Select(track => track.RatingKey)
                .Where(rk => rk != -1)];

            if (trackRatingKeys.Count == 0)
            {
                Logger.Write("No valid tracks found to add to the playlist.");
                return;
            }

            SendTrackBatchesToPlex(ratingKey, trackRatingKeys);
            Logger.Write($"Added {GrammarHelper.Pluralise(trackRatingKeys.Count, "track", "tracks")} to playlist.", true);
        }

        /// <summary>
        /// Sends batches of track ratingKeys to Plex to add them to a playlist.
        /// </summary>
        /// <param name="ratingKey">The ratingKey of the Plex playlist.</param>
        /// <param name="trackRatingKeys">The ratingKeys of the tracks to add, in playlist order.</param>
        public static void SendTrackBatchesToPlex(long ratingKey, List<long> trackRatingKeys)
        {
            const int MaxUrlLength = 1024;
            string baseUrl = $"/playlists/{ratingKey}/items?uri=server://{Globals.MachineIdentifier}/com.plexapp.plugins.library/library/metadata/";

            StringBuilder currentBatch = new(baseUrl);
            int requests = 0;  // Counter to track number of requests sent

            foreach (var key in trackRatingKeys)
            {
                string keyStr = key.ToString(CultureInfo.InvariantCulture);

                if (currentBatch.Length + keyStr.Length + 1 > MaxUrlLength)  // +1 for comma
                {
                    // Send the current batch
                    GetHttpResponse(HttpMethod.Put, currentBatch.ToString().TrimEnd(','));
                    currentBatch.Clear();
                    currentBatch.Append(baseUrl);
                    requests++;  // Increment the request count
                }

                currentBatch.Append(keyStr).Append(',');
            }

            if (currentBatch.Length > baseUrl.Length)
            {
                GetHttpResponse(HttpMethod.Put, currentBatch.ToString().TrimEnd(','));
                requests++;  // Increment the request count for the last batch
            }

            // Log the number of requests made (log to text file only)
            Logger.Write($"Sent {GrammarHelper.Pluralise(requests, "HTTP request", "HTTP requests")} to Plex to add tracks to playlist.", true);
        }

        /// <summary>
        /// Checks if all tracks in a specified Plex playlist belong to the current library.
        /// </summary>
        /// <param name="playlistRatingKey">The ratingKey of the playlist to check.</param>
        /// <returns>True if all tracks belong to the current library; otherwise, false.</returns>
        public static bool IsAllPlaylistContentInThisLibrary(long playlistRatingKey)
        {
            // Fetch the playlist details
            string urlPath = $"/playlists/{playlistRatingKey}/items";
            string responseContent = GetHttpResponse(HttpMethod.Get, urlPath);

            // Parse the XML response
            var tracks = XElement.Parse(responseContent).Elements("Track");

            foreach (var track in tracks)
            {
                string? librarySectionID = track.Attribute("librarySectionID")?.Value;

                // If librarySectionID is missing or doesn't match the current library, return false
                if (string.IsNullOrEmpty(librarySectionID) || librarySectionID != Globals.PlexLibrary.ToString(CultureInfo.InvariantCulture))
                    return false;
            }

            // All tracks belong to the current library
            return true;
        }

        /// <summary>True once DeleteAllPlaylists has deleted the playlists</summary>
        public static bool AllPlaylistsDeleted { get; private set; }

        /// <summary>
        /// Deletes all playlists stored in Globals.PlexPlaylistList by issuing delete API calls to Plex.
        /// Once completed, it refreshes the list of playlists by calling FetchAndStorePlaylists.
        /// </summary>
        public static void DeleteAllPlaylists()
        {
            if (!Globals.DeleteAll || AllPlaylistsDeleted)
                return;

            AllPlaylistsDeleted = true;

            foreach (var playlist in Globals.PlexPlaylistList)
                DeletePlaylist(playlist.RatingKey);

            Logger.Write("Deleted all playlists from Plex.");

            // Refresh the list of playlists
            FetchAndStorePlaylists();
        }

        /// <summary>
        /// Compares the content of a Plex playlist with the imported playlist to determine if they are identical.
        /// </summary>
        /// <param name="ratingKey">The ratingKey of the Plex playlist to check.</param>
        /// <returns>True if the playlists have identical content, otherwise false.</returns>
        public static bool IsPlaylistContentIdentical(long ratingKey)
        {
            // Fetch the current content of the Plex playlist

            string fetchPlaylistUrl = $"/playlists/{ratingKey}/items";
            string playlistXml = GetHttpResponse(HttpMethod.Get, fetchPlaylistUrl);

            if (string.IsNullOrEmpty(playlistXml))
            {
                Console.WriteLine("Failed to fetch the playlist content. Nothing returned.");
                return false;
            }

            // Parse the Plex playlist ratingKeys from the XML response

            List<long> plexRatingKeys = [];
            foreach (var track in XDocument.Parse(playlistXml).Descendants("Track"))
                if (long.TryParse(track.Attribute("ratingKey")?.Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out long rk) && rk != -1)
                    plexRatingKeys.Add(rk);

            // Collect ratingKeys from the imported playlist

            List<long> importedRatingKeys = [.. Globals.ImportedPlaylist
                .Select(track => track.RatingKey)
                .Where(rk => rk != -1)];

            // Compare counts

            if (plexRatingKeys.Count != importedRatingKeys.Count)
            {
                Logger.Write($"Playlist '{PlaylistImporter.ImportedPlaylistTitle}' will be updated - {plexRatingKeys.Count} on Plex vs {importedRatingKeys.Count} in import.", true);
                return false;
            }

            // Compare order

            for (int i = 0; i < importedRatingKeys.Count; i++)
                if (plexRatingKeys[i] != importedRatingKeys[i])
                {
                    Logger.Write($"Playlist '{PlaylistImporter.ImportedPlaylistTitle}' will be updated - ratingKeys differ at index {i}: Plex={plexRatingKeys[i]}, Import={importedRatingKeys[i]}", true);
                    return false;
                }

            // If all checks passed, the playlists are identical

            return true;
        }

        /// <summary>
        /// Checks connectivity to the Plex server by querying the /identity/ endpoint.
        /// Extracts the machineIdentifier if the connection is successful.
        /// </summary>
        /// <returns>True if the Plex server is reachable and the machineIdentifier is retrieved, otherwise False.</returns>
        public static bool CheckPlexConnectivity()
        {
            try
            {
                string urlPath = "/";
                string responseContent = GetHttpResponse(HttpMethod.Get, urlPath);

                // Parse the XML response
                var xml = XElement.Parse(responseContent);
                string? identifier = xml.Attribute("machineIdentifier")?.Value;
                string? myPlexUsername = xml.Attribute("myPlexUsername")?.Value;
                string? managedUser = xml.Element("User")?.Attribute("title")?.Value;

                if (string.IsNullOrEmpty(identifier))
                {
                    Logger.Write("Connected to Plex, but machineIdentifier not found in response.");
                    Logger.Write($"Missing machine identifier in output: {responseContent}", true);
                    return false;
                }
                Logger.Write("Successfully connected to Plex server.");

                Logger.Write($"machineIdentifier is {identifier.Length} characters long. First four are: {identifier[..Math.Min(identifier.Length, 4)]}", true);
                Globals.MachineIdentifier = identifier;

                if (!string.IsNullOrEmpty(managedUser))
                    Logger.Write($"Uploading to managed user: {managedUser}");
                else
                    Logger.Write($"Uploading to Plex user: {myPlexUsername}");
                
                return true;
            }
            catch (Exception ex)
            {
                Logger.Write($"Failed to connect to Plex server: {ex.Message}");

                // Determine the likely issue based on the exception
                if (ex.Message.Contains("401", StringComparison.Ordinal) || ex.Message.Contains("Unauthorized", StringComparison.Ordinal))
                {
                    Logger.Write("Possible cause: The Plex token provided is not valid.");
                    Logger.Write("More info: https://support.plex.tv/articles/204059436-finding-an-authentication-token-x-plex-token/");
                }
                else if (ex.Message.Contains("404", StringComparison.Ordinal) || ex.Message.Contains("Not Found", StringComparison.Ordinal))
                {
                    Logger.Write("Possible cause: The Plex server URL and/or port number is incorrect.");
                }
                else if (ex.Message.Contains("forcibly closed by the remote host", StringComparison.Ordinal) || ex.Message.Contains("Connection reset by peer", StringComparison.Ordinal))
                {
                    Logger.Write($"Possible cause: Plex may require HTTPS connections. Try using --server https://{Globals.PlexHost}");
                    Logger.Write("or change your \"Secure Connections\" setting to \"Prefer\" instead.");
                    Logger.Write("More info: https://support.plex.tv/articles/200430283-network/");
                }
                else
                    Logger.Write("General connectivity issue. Please check your network or Plex server settings.");

                return false;
            }
        }

        /// <summary>
        /// Deletes all items in a Plex playlist without deleting the playlist itself.
        /// </summary>
        /// <param name="ratingKey">The ratingKey of the Plex playlist to clear.</param>
        /// <returns>True if the items were deleted successfully, false if the DELETE request failed.</returns>
        public static bool DeleteAllItemsInPlaylist(long ratingKey)
        {
            // URL to delete all items from the playlist
            string clearPlaylistUrl = $"/playlists/{ratingKey}/items";

            // Send the DELETE request to clear all items
            try
            {
                GetHttpResponse(HttpMethod.Delete, clearPlaylistUrl);
            }
            catch (Exception ex)
            {
                Logger.Write($"Failed to delete items from playlist {ratingKey}: {ex.Message}");
                return false;
            }

            Logger.Write($"All items in playlist {ratingKey} have been deleted.", true);
            return true;
        }

        /// <summary>
        /// Deletes a specific playlist from Plex using its ratingKey. All contents and the
        /// playlist itself will be deleted.
        /// </summary>
        /// <param name="ratingKey">The ratingKey of the playlist to delete.</param>
        public static void DeletePlaylist(long ratingKey)
        {
            string deleteUrl = $"/playlists/{ratingKey}";

            try
            {
                GetHttpResponse(HttpMethod.Delete, deleteUrl);
            }
            catch (Exception ex)
            {
                Logger.Write($"Failed to delete playlist with ratingKey {ratingKey}: {ex.Message}");
                PlexService.TotalFailures++;
                return;
            }

            Logger.Write($"Deleted playlist with ratingKey {ratingKey} from Plex.", true);
            PlexService.TotalPlaylistsDeleted++;
        }

        /// <summary>
        /// Locates the Plex music library by querying the Plex server for all library sections and identifying the one defined as music.
        /// If there is more than one, then advise the user that they must use -l (or --library) and then list all IDs and
        /// associated library name to help them decide. If the user has already specified a library, then it is validated
        /// to ensure it exists and is a music library.
        /// </summary>
        /// <returns>true if a music library was chosen, false if the user must fix the library or Plex has none</returns>
        public static bool LocatePlexMusicLibrary()
        {
            string urlPath = "/library/sections";
            string responseContent = GetHttpResponse(HttpMethod.Get, urlPath);

            // Walk through the response making a list of all library IDs, their respective name and type

            var container = XElement.Parse(responseContent);
            List<(int Id, string Name, string Type)> allLibraries = [];

            foreach (var directory in container.Elements("Directory"))
            {
                string? keyStr = directory.Attribute("key")?.Value;
                string? title = directory.Attribute("title")?.Value;
                string? type = directory.Attribute("type")?.Value;

                if (!int.TryParse(keyStr, NumberStyles.Integer, CultureInfo.InvariantCulture, out int key))
                    continue;

                if (string.IsNullOrEmpty(title) || string.IsNullOrEmpty(type))
                    continue;

                allLibraries.Add((key, title, type));
            }

            // If the user specified a library, check that it exists and is a music library

            if (Globals.PlexLibrary != -1)
            {
                var chosen = allLibraries.FirstOrDefault(l => l.Id == Globals.PlexLibrary);

                if (chosen.Name == null)
                {
                    Logger.Write($"Error: Plex library ID {Globals.PlexLibrary} does not exist on the Plex server.");
                    return false;
                }

                if (chosen.Type != "artist")
                {
                    Logger.Write($"Error: Plex library ID {Globals.PlexLibrary} ({chosen.Name}) is not a music library.");
                    return false;
                }

                // Library exists and is a music library, so we can continue
                Logger.Write($"Using specified Plex library ID {Globals.PlexLibrary} ({chosen.Name})");

                // Let the user know if specifying the library was unnecessary
                if (allLibraries.Count(l => l.Type == "artist") == 1)
                    Logger.Write("Note: Plex only has one music library, specifying -l (or --library) is not necessary.");

                return true;
            }

            // If there are no music libraries then we can't continue

            var musicLibraries = allLibraries.Where(l => l.Type == "artist").Select(l => (l.Id, l.Name)).ToList();
            if (musicLibraries.Count == 0)
            {
                Logger.Write("Error: No music libraries were found on the Plex server.");
                return false;
            }

            // If there is only 1 music library then use that

            if (musicLibraries.Count == 1)
            {
                Logger.Write($"Found Plex library ID {musicLibraries[0].Id} ({musicLibraries[0].Name})");
                Globals.PlexLibrary = musicLibraries[0].Id;
                return true;
            }

            // If there is more than 1 library then we need to tell the user to specify which one to use
            // and then list all the IDs and names

            Console.WriteLine();
            Console.ForegroundColor = ConsoleColor.Yellow;
            Console.WriteLine(" ⚠️ Warning: More than one music library was found on Plex!");
            Console.ResetColor();
            Console.WriteLine();
            Console.WriteLine("    You need to specify which library to use with the -l (or");
            Console.WriteLine("     --library) option. Available libraries are:");
            Console.WriteLine();
            Console.WriteLine("     ID    Name");
            Console.WriteLine("    ------------------------------");

            // Sort by ID for better readability
            musicLibraries.Sort((a, b) => a.Id.CompareTo(b.Id)); 

            foreach (var (id, name) in musicLibraries)
                Console.WriteLine($"    {id.ToString(CultureInfo.InvariantCulture),3}    {name}");

            Console.WriteLine();
            Console.WriteLine("    For more information, please read the FAQ:");
            Console.WriteLine("      https://github.com/mrsilver76/listporter/blob/main/FAQ.md#multiplelibraries");

            return false;
        }
    }
}
