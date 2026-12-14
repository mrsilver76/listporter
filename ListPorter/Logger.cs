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
using System.Runtime.InteropServices;

namespace ListPorter
{
    /// <summary>
    /// Simple application logger that writes timestamped messages to a daily rotating log. Logs older than
    /// 14 days are automatically deleted. The logger also writes messages to the console.
    /// </summary>
    internal static class Logger
    {
        /// <summary>The open log file, or null before Initialise and after Shutdown.</summary>
        private static StreamWriter? _writer;
        /// <summary>True once Initialise has run.</summary>
        private static bool _initialised;
        /// <summary>Keeps the SIGTERM handler registered for the life of the process.</summary>
        private static PosixSignalRegistration? _sigtermRegistration;
        /// <summary>Stops two threads writing to the log file at once.</summary>
        private static readonly Lock _lock = new();

        /// <summary>
        /// Initialise the logger with the specified log folder path. This will create the folder if it doesn't exist,
        /// open today's log file, and delete log files older than 14 days.
        /// </summary> 
        /// <param name="logFolderPath">Path to folder containing logs</param>
        /// <exception cref="ArgumentException"></exception>
        public static void Initialise(string logFolderPath)
        {
            lock (_lock)
            {
                if (_initialised)
                    return;

                if (string.IsNullOrEmpty(logFolderPath))
                    throw new ArgumentException("logFolderPath cannot be null or empty", nameof(logFolderPath));

                Directory.CreateDirectory(logFolderPath);

                // Delete log files older than 14 days

                foreach (var file in Directory.GetFiles(logFolderPath, "*.log"))
                {
                    DateTime lastModified = File.GetLastWriteTime(file);
                    if ((DateTime.Now - lastModified).TotalDays > 14)
                        File.Delete(file);
                }

                string logFileName = $"log-{DateTime.Now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}.log";
                string logFilePath = Path.Combine(logFolderPath, logFileName);

                _writer = new StreamWriter(new FileStream(logFilePath, FileMode.Append, FileAccess.Write, FileShare.Read))
                {
                    AutoFlush = true
                };

                AppDomain.CurrentDomain.ProcessExit += (_, __) => Shutdown();
                Console.CancelKeyPress += (_, e) =>
                {
                    Write("CTRL+C pressed, shutting down...");
                    Shutdown();
                    e.Cancel = false;
                };
                _sigtermRegistration = PosixSignalRegistration.Create(PosixSignal.SIGTERM, context =>
                {
                    Write("SIGTERM received, shutting down...");
                    Shutdown();
                    context.Cancel = false;
                });
                AppDomain.CurrentDomain.UnhandledException += (sender, e) =>
                {
                    // Make sure that the cursor is visible again if we crash (not possible when output is redirected)
                    if (!Console.IsOutputRedirected)
                        Console.CursorVisible = true;

                    // Keep a record of the crash in the log file (file only, as the runtime reports it on the console)
                    Write($"Unhandled exception: {e.ExceptionObject}", true);
                };

                // Hide the console cursor to prevent it from distracting from log messages
                // (not possible when output is redirected, so skip it then)
                if (!Console.IsOutputRedirected)
                    Console.CursorVisible = false;

                _initialised = true;
            }
        }

        /// <summary>
        /// Write a message to the log file and console with a timestamp.
        /// </summary>
        /// <param name="message">The message to log</param>
        /// <param name="verbose">True to write to the log file only. False (the default) also writes to the console.</param>
        public static void Write(string message, bool verbose = false)
        {
            lock (_lock)
            {
                if (_writer == null)
                    throw new InvalidOperationException("Logger not initialised. Call Logger.Initialise() first.");

                string tsDate = DateTime.Now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                string tsTime = DateTime.Now.ToString("HH:mm:ss", CultureInfo.InvariantCulture);

                // Mask the Plex user in the log file only (the console still shows the original message)
                string logMessage = message;
                if (message.StartsWith("Uploading to Plex user: ", StringComparison.Ordinal))
                    logMessage = MaskPlexUser(message);

                string logEntry = $"[{tsDate} {tsTime}] {logMessage}";

                // Redact the Plex token from log entries
                if (!string.IsNullOrEmpty(Globals.PlexToken))
                    logEntry = logEntry.Replace(Globals.PlexToken, "[PLEX-TOKEN]");

                // Redact the Plex machine identifier from log entries
                if (!string.IsNullOrEmpty(Globals.MachineIdentifier))
                    logEntry = logEntry.Replace(Globals.MachineIdentifier, "[PLEX-MACHINE-ID]");

                _writer.WriteLine(logEntry);
                if (!verbose)
                    Console.WriteLine($"[{tsTime}] {message}");
            }
        }

        /// <summary>
        /// Masks the Plex user in an "Uploading to Plex user: " message if it looks like an email address, so
        /// that it isn't leaked into log files.
        /// </summary>
        /// <param name="message">The message starting with "Uploading to Plex user: "</param>
        /// <returns>The message with any email address masked, or unchanged if the user isn't an email address</returns>
        private static string MaskPlexUser(string message)
        {
            const string Prefix = "Uploading to Plex user: ";
            string user = message[Prefix.Length..];

            int at = user.IndexOf('@');
            if (at < 0)
                return message;

            string local = user[..at];
            string domain = user[(at + 1)..];

            return Prefix + MaskKeepingEnds(local, false) + "@" + MaskKeepingEnds(domain, true);
        }

        /// <summary>
        /// Replaces every character with '*' except the first and last, and optionally except for dots.
        /// </summary>
        /// <param name="value">The text to mask.</param>
        /// <param name="keepDots">True to leave dots unmasked.</param>
        /// <returns>The text with every character except the first and last replaced by '*'.</returns>
        private static string MaskKeepingEnds(string value, bool keepDots)
        {
            char[] chars = value.ToCharArray();
            for (int i = 1; i < chars.Length - 1; i++)
            {
                if (keepDots && chars[i] == '.')
                    continue;
                chars[i] = '*';
            }
            return new string(chars);
        }

        /// <summary>
        /// Close the log file cleanly. Called automatically when the process exits and
        /// when someone presses CTRL+C.
        /// </summary>
        private static void Shutdown()
        {
            // Restore the console cursor visibility
            if (!Console.IsOutputRedirected)
                Console.CursorVisible = true;

            lock (_lock)
            {
                _writer?.Dispose();
                _writer = null;
                _initialised = false;
            }
        }
    }
}
