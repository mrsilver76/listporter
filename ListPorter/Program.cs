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

namespace ListPorter
{
    /// <summary>Entry point. Runs each stage of the playlist upload in order and returns the exit code.</summary>
    internal sealed class Program
    {
        static int Main(string[] args)
        {
            try
            {
                // Let's go UTF8!
                Console.OutputEncoding = System.Text.Encoding.UTF8;
            }
            catch
            {
                // Oops, looks like we aren't
            }

            // Initialise logging
            string logFolder = Path.Combine(Globals.AppDataPath, "Logs");
            try
            {
                Logger.Initialise(logFolder);
            }
            catch (Exception ex)
            {
                // The logger is not available, so this can only go to the console
                Console.WriteLine($"ERROR: Cannot open the log file in '{logFolder}': {ex.Message}");
                return 1;
            }

            Logger.Write("ListPorter started.", true);

            try
            {
                // Parse the arguments before showing the header. The header shows some of the settings and
                // logs the command line, and the Plex token is only redacted in the log once it is known.
                CommandLineParser.ParseArguments(args);

                // Show the header
                ConsoleOutput.ShowHeader();

                // Check connectivity
                if (!PlexClient.CheckPlexConnectivity())
                    return 1;

                // Find (or validate) the music library
                if (!PlexClient.LocatePlexMusicLibrary())
                    return 1;

                // Update the Plex library (if the option is enabled)
                if (!PlexClient.UpdatePlexLibrary())
                    return 1;

                // Fetch and store all tracks from the Plex library
                if (!PlexClient.FetchAndStoreTracks())
                    return 1;

                // Build fuzzy path map if fuzzy matching is enabled
                if (!PlexService.BuildFuzzyPathMap())
                    return 1;

                // Fetch and store all playlists from Plex
                PlexClient.FetchAndStorePlaylists(true);

                // Find M3U/M3U8 files to import from the specified directory. Nothing to import isn't a failure.
                if (!PlaylistImporter.FindM3UToImport(Globals.PathToImport))
                    return 0;

                // Loop through each M3U file found and process the playlist. If the delete option is
                // enabled, ProcessPlaylist deletes all Plex playlists once the first file has loaded.
                foreach (var m3uFile in PlaylistImporter.M3UFilesToImport)
                    PlexService.ProcessPlaylist(m3uFile);

                // Nothing loaded, so --delete never ran. Let's say something.
                if (Globals.DeleteAll && !PlexClient.AllPlaylistsDeleted)
                    Logger.Write("No playlist file could be loaded, so no playlists were deleted from Plex.");

                // Mirror playlists if the option is enabled
                if (Globals.MirrorPlaylists)
                    PlexService.MirrorPlaylists();

                ConsoleOutput.DisplayResults();

                // Check for latest release
                ConsoleOutput.CheckLatestRelease();

                // Something failed along the way (it has already been logged), so let scripts know
                if (PlexService.TotalFailures > 0)
                    return 1;

                return 0;
            }
            catch (Exception ex)
            {
                // Any failure not handled where it happens ends the run here. The console gets the
                // message, and the log file gets the full exception for troubleshooting.
                Logger.Write($"Unexpected error: {PlexClient.GetFullExceptionMessage(ex)}");
                Logger.Write(ex.ToString(), true);
                return 1;
            }
        }
    }
}
