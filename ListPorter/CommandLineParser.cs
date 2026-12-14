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

using System.Globalization;

namespace ListPorter
{
    /// <summary>Parses and validates the command line, storing the settings in Globals.</summary>
    internal sealed class CommandLineParser
    {
        /// <summary>Command line options that must be followed by a value</summary>
        private static readonly HashSet<string> OptionsWithValue =
        [
            "-s", "--server",
            "-t", "--token",
            "-l", "--library",
            "-i", "--import",
            "-b", "--base-path",
            "-f", "--find",
            "-r", "--replace"
        ];

        /// <summary>
        /// Parses command line arguments.
        /// </summary>
        /// <param name="args">Command line arguments</param>
        public static void ParseArguments(string[] args)
        {
            if (args.Length == 0)
                ConsoleOutput.DisplayUsage();

            // Loop through all arguments
            for (int i = 0; i < args.Length; i++)
            {
                string arg = args[i].ToLower(CultureInfo.InvariantCulture);

                // Every option that takes a value must have one following it

                if (OptionsWithValue.Contains(arg) && i + 1 >= args.Length)
                    ConsoleOutput.DisplayUsage($"Option '{arg}' requires a value.");

                // Parse each individual argument

                if (arg == "/?" || arg == "-h" || arg == "--help")
                    ConsoleOutput.DisplayUsage();
                else if (arg == "-s" || arg == "--server")
                {
                    ParseServerAndPort(args[i + 1]);
                    i++;  // Skip next argument as it's the value
                }
                else if (arg == "-t" || arg == "--token")
                {
                    Globals.PlexToken = args[i + 1];
                    i++;  // Skip next argument as it's the value
                }
                else if (arg == "-l" || arg == "--library")
                {
                    if (int.TryParse(args[i + 1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int level))
                    {
                        Globals.PlexLibrary = level;
                        i++;  // Skip next argument as it's the value
                    }
                    else
                        ConsoleOutput.DisplayUsage("Invalid Plex library ID.");
                }
                else if (arg == "-i" || arg == "--import")
                {
                    Globals.PathToImport = args[i + 1];
                    i++;
                }
                else if (arg == "-b" || arg == "--base-path")
                {
                    Globals.BasePath = args[i + 1];
                    i++;
                }
                // --delete-all is the original name of --delete. Both are accepted.
                else if (arg == "-d" || arg == "--delete" || arg == "--delete-all")
                    Globals.DeleteAll = true;
                else if (arg == "-m" || arg == "--mirror")
                    Globals.MirrorPlaylists = true;
                else if (arg == "-f" || arg == "--find")
                {
                    Globals.FindText = args[i + 1];
                    i++;
                }
                else if (arg == "-r" || arg == "--replace")
                {
                    Globals.ReplaceText = args[i + 1];
                    i++;
                }
                else if (arg == "-u" || arg == "--unix" || arg == "--linux")  // Allow --linux as an alias for --unix
                    Globals.PathStyleOption = Globals.PathStyle.ForceLinux;
                else if (arg == "-w" || arg == "--windows")
                    Globals.PathStyleOption = Globals.PathStyle.ForceWindows;
                else if (arg == "-v" || arg == "--verbose")
                    Globals.VerboseMode = true;
                else if (arg == "-x" || arg == "--exact-only")  // Disable fuzzy matching
                    Globals.UseFuzzyMatching = false;
                else if (arg == "-fm" || arg == "--fallback" || arg == "--fallback-match" || arg == "--fallback-matching")
                    Globals.FallbackMatching = true;
                else if (arg == "-k" || arg == "--update")  // Update Plex library before importing
                    Globals.UpdateLibrary = true;
                else if (arg == "-nc" || arg == "--no-check")
                    Globals.GitHubVersionCheck = false;
                else if (arg.StartsWith('/') || arg.StartsWith('-'))
                    ConsoleOutput.DisplayUsage($"Unknown option: {arg}");
                else  // It's not a known argument
                    ConsoleOutput.DisplayUsage($"Unrecognised argument '{args[i]}'.");
            }

            // Perform validation of required parameters
            Validate();
        }

        /// <summary>
        /// Parses the value of the server option (an optional http:// or https:// prefix, a host and an optional
        /// port) into the Globals settings. Shows the usage and exits if the port or the format is invalid.
        /// </summary>
        /// <param name="serverArg">The server value from the command line, such as https://myserver:32400.</param>
        private static void ParseServerAndPort(string serverArg)
        {
            if (serverArg.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            {
                Globals.UsingSecureConnection = true;
                serverArg = serverArg["https://".Length..];
            }
            else if (serverArg.StartsWith("http://", StringComparison.OrdinalIgnoreCase))
            {
                Globals.UsingSecureConnection = false;
                serverArg = serverArg["http://".Length..];
            }
            else
                Globals.UsingSecureConnection = false;  // No prefix means a plain http connection

            // Now split on ':'
            string[] bits = serverArg.Split(':');

            if (bits.Length == 1)
                Globals.PlexHost = bits[0];
            else if (bits.Length == 2)
            {
                Globals.PlexHost = bits[0];
                if (int.TryParse(bits[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int port))
                    Globals.PlexPort = port;
                else
                    ConsoleOutput.DisplayUsage($"Invalid Plex port ({bits[1]})");
            }
            else
                ConsoleOutput.DisplayUsage($"Invalid format of Plex host and port ({serverArg})");
        }

        /// <summary>
        /// Checks that the token and import path are given and valid, then turns on path rewriting (and turns off
        /// fuzzy matching) if any rewrite options were set. Shows the usage and exits on a problem.
        /// </summary>
        private static void Validate()
        {
            if (string.IsNullOrEmpty(Globals.PlexToken))
                ConsoleOutput.DisplayUsage("Missing Plex token (-t)");

            if (string.IsNullOrEmpty(Globals.PathToImport))
                ConsoleOutput.DisplayUsage("Missing path or filename of playlists to import (-i)");

            if (string.IsNullOrEmpty(Globals.FindText) && !string.IsNullOrEmpty(Globals.ReplaceText))
                ConsoleOutput.DisplayUsage($"No text to find defined for replacement text ('{Globals.ReplaceText}')");

            if (Globals.PathToImport != null && !Directory.Exists(Globals.PathToImport) && !File.Exists(Globals.PathToImport))
                ConsoleOutput.DisplayUsage($"Path to import does not exist ({Globals.PathToImport})");

            if (Globals.PathToImport != null && File.Exists(Globals.PathToImport))
            {
                string extension = Path.GetExtension(Globals.PathToImport);
                if (!extension.Equals(".m3u", StringComparison.OrdinalIgnoreCase) && !extension.Equals(".m3u8", StringComparison.OrdinalIgnoreCase))
                    ConsoleOutput.DisplayUsage($"Path to import is not an M3U or M3U8 file ({Globals.PathToImport})");
            }

            // If FindText or BasePath is configured, then turn off fuzzy path matching.

            if (!string.IsNullOrEmpty(Globals.FindText) || !string.IsNullOrEmpty(Globals.BasePath))
            {
                Globals.UsingPathRewriting = true;
                Globals.UseFuzzyMatching = false;
                Logger.Write("Path rewriting enabled, fuzzy path matching is disabled.", true);
            }

            // If the user has defined --windows or --linux without any FindText or BasePath, then
            // fuzzy matching will still be enabled and these options will be ignored.

            if (Globals.UseFuzzyMatching && Globals.PathStyleOption != Globals.PathStyle.Auto)
            {
                string styleName = "Unix";
                if (Globals.PathStyleOption == Globals.PathStyle.ForceWindows)
                    styleName = "Windows";

                Logger.Write($"Warning: Forcing path style to {styleName} will have no effect on fuzzy matching.", true);
            }
        }
    }
}