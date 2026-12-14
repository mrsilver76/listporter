# ListPorter

<p><img src="https://img.shields.io/badge/Windows-supported-0078D6?logo=windows&logoColor=white" alt="Windows"> <img src="https://img.shields.io/badge/Linux-supported-FCC624?logo=linux&logoColor=black" alt="Linux"> <img src="https://img.shields.io/badge/macOS-supported-000000?logo=apple&logoColor=white" alt="macOS"> <img src="https://img.shields.io/badge/.NET-C%23-512BD4?logo=dotnet&logoColor=white" alt=".NET/C#"> 
<img src="https://img.shields.io/github/license/mrsilver76/listporter?logo=gnu&logoColor=white" alt="GPL License"> <img src="https://img.shields.io/github/stars/mrsilver76/listporter" alt="total stars"></p>

_A cross-platform command-line tool (Windows, Linux, macOS) for importing standard or extended `.m3u` audio playlists into [Plex Media Server](https://www.plex.tv/media-server-downloads/). Supports fuzzy path matching, path rewriting, and optional mirroring._

ListPorter works with playlists exported by common music players and library managers, including [iTunes](https://support.apple.com/HT210384), [MusicBee](https://getmusicbee.com/), [MediaMonkey](https://www.mediamonkey.com/), [foobar2000](https://www.foobar2000.org/), [Swinsian](https://swinsian.com/), [Rhythmbox](https://wiki.gnome.org/Apps/Rhythmbox) and [Strawberry](https://www.strawberrymusicplayer.org/).

> [!TIP]
> **iTunes on Windows does not provide a practical way to bulk export playlists.**<br>
> [TuneLift](https://github.com/mrsilver76/tunelift) is a Windows-only companion tool that exports all iTunes playlists to standard `.m3u` files for use with ListPorter.

## 🧰 Features
* 💻 Runs on Windows 10 & 11, Linux (x64, ARM64, ARM32) and macOS (Intel & Apple Silicon).
* 📂 Imports standard or extended M3U audio playlists to Plex.
* 🌐 Works with any Plex server platform (Windows, Linux, NAS, macOS) via the Plex API.
* ⏳ Triggers a Plex library update/scan before import to include new tracks.
* ✅ Skips importing playlists that haven't changed.
* 🪞 Mirrors Plex playlists to match imported M3U files.
* 🎯 Fuzzy matching logic (using last three path parts) to improve playlist-to-Plex matching.
* 🔎 Optional fallback matching (by track duration, title and artist) for drastically different file names.
* 🔁 Force playlist paths to use `/` or `\` to match your Plex server's file format.
* 🛠️ Rewrite playlist paths using find & replace rules to match your Plex library.
* 🧭 Prepend a base path to support relative paths in playlists.
* 🧹 Optionally deletes existing playlists in the music library before import.
* 🔗 Preserves playlist IDs when updating, to maintain compatibility with external players (e.g. Sonos).
* 📘 Logs activity to timestamped text files.

## 📦 Download

Get the latest version from https://github.com/mrsilver76/listporter/releases.

There is no installer. Download the file for your platform and run it from the command line. Synology DSM is different, as ListPorter runs inside Docker there (see the [Synology notes](#synology-dsm-users)).

Each release includes the following files (`x.x.x` denotes the version number):

|Platform|Download|
|:--------|:-----------|
|Microsoft Windows 10 & 11|`ListPorter-x.x.x-win-x64.exe` ✅ **Most users should choose this**|
|Linux (64-bit Intel/AMD)|`ListPorter-x.x.x-linux-x64`|
|Linux (64-bit ARM), e.g. Pi 4 and newer|`ListPorter-x.x.x-linux-arm64`|
|Linux (32-bit ARM), e.g. 32-bit Raspberry Pi OS on a Pi 2 or newer|`ListPorter-x.x.x-linux-arm`|
|Synology DSM|`ListPorter-x.x.x-linux-x64` 🐳 Run via Docker / Container Manager|
|macOS (Apple Silicon)|`ListPorter-x.x.x-osx-arm64`|
|macOS (Intel)|`ListPorter-x.x.x-osx-x64`|
|Other/Developers|Source code (zip / tar.gz)|

### Windows users

- Download `ListPorter-x.x.x-win-x64.exe` and run it from the command line.
- If you get an error saying .NET 10 is missing, install the .NET Runtime (x64) from the [.NET 10.0 download page](https://dotnet.microsoft.com/en-us/download/dotnet/10.0/runtime), then run it again.

### macOS users

- Download the appropriate binary for your platform (see table above).
- Install the [.NET 10.0 runtime](https://dotnet.microsoft.com/en-us/download/dotnet/10.0/runtime). Slightly more technical information can be found [here](https://learn.microsoft.com/en-gb/dotnet/core/install/macos).
- ⚠️ Do not install the SDK, ASP.NET Core Runtime, or Desktop Runtime.
- Make the downloaded file executable: `chmod +x ListPorter-x.x.x-<your-platform>`
- If you get `zsh: killed` when running the executable then:
  - Apply an ad-hoc code signature: `codesign --force --deep --sign - ListPorter-x.x.x-<your-platform>`
  - Remove the quarantine attribute: `xattr -d com.apple.quarantine ListPorter-x.x.x-<your-platform>`

### Linux users

- Download the appropriate binary for your platform (see table above).
- Install the [.NET 10.0 runtime](https://dotnet.microsoft.com/en-us/download/dotnet/10.0/runtime). Slightly more technical information can be found [here](https://learn.microsoft.com/en-gb/dotnet/core/install/linux).
- ⚠️ Do not install the SDK, ASP.NET Core Runtime, or Desktop Runtime.
- Make the downloaded file executable: `chmod +x ListPorter-x.x.x-<your-platform>`

### Synology DSM users

- Only Plus-series models (e.g. DS918+, DS920+) support Docker/Container Manager. Value and J-series models cannot run ListPorter this way.
- For DSM 7.2+, use Container Manager; older versions use the Docker package.
- Install the [.NET 10.0 Linux runtime](https://learn.microsoft.com/en-gb/dotnet/core/install/linux?WT.mc_id=dotnet-35129-website) inside the container or use a [.NET container image](https://learn.microsoft.com/en-gb/dotnet/core/docker/introduction#net-images).
- ⚠️ Do not install the SDK, ASP.NET Core Runtime, or Desktop Runtime.
- Use the `ListPorter-x.x.x-linux-x64` binary inside the container.
- Mount your playlist folder into the container with read access and ensure network access to Plex.

### Platform testing notes

* Tested extensively: Windows 11  
* Tested moderately: Linux (64-bit ARM, Raspberry Pi 5 only)  
* Not tested: Windows 10, Linux (x64), Linux (32-bit ARM), Synology DSM (via Container Manager), macOS (x64 & Apple Silicon)

>[!NOTE]
>ListPorter has never been run by the developer on macOS or Synology DSM, or inside Docker, so the instructions above for those setups are untested. It should work, but help will be limited, mainly to questions about ListPorter itself rather than about setting up those environments.

## 🚀 Quick start guide

### Most people only need this command

```
ListPorter -t ABCDEFG -i "C:\Playlists" -k
```

Change these to suit you:

- `ListPorter`: the name of the file you downloaded, e.g. `ListPorter-x.x.x-win-x64.exe`
- `ABCDEFG`: your [Plex token](https://support.plex.tv/articles/204059436-finding-an-authentication-token-x-plex-token/)
- `C:\Playlists`: the folder holding your playlists, or a single playlist file

This finds your music library (if you have only one), asks Plex to scan it for new songs (`-k`), then imports your playlists, using fuzzy matching where the paths differ.

>[!TIP]
>- If Plex is on a different computer, add `-s` followed by its name or address.
>- To ensure Plex contains only the playlists in your import folder, add `--mirror` (`-m`).

### A more advanced scenario

```
ListPorter -s pimachine -t ABCDEFG -l 10 -i "C:\Playlists" -u -f "C:/Users/MrSilver/Music/iTunes/iTunes Media/Music" -r "/home/pi/music" -d
```

Change these to suit you:

- `ListPorter`: the name of the file you downloaded
- `pimachine`: your Plex server's name or address
- `ABCDEFG`: your Plex token
- `10`: your music library's ID (if you have more than one and leave out `-l`, ListPorter lists them)
- `C:\Playlists`: the folder holding your playlists, or a single playlist file
- `C:/Users/MrSilver/Music/iTunes/iTunes Media/Music`: the start of the music paths in your playlists, written with forward slashes
- `/home/pi/music`: where that same music is on the Plex server

This is for playlists created on Windows going into a Plex server on Linux, where fuzzy matching isn't enough or you would rather match on exact paths. It converts backslashes to forward slashes (`-u`), swaps the start of each path (`-f` and `-r`, which also turns fuzzy matching off), deletes the existing playlists (`-d`), then imports yours.

>[!CAUTION]
>This example deletes existing Plex playlists before import. Only use `--delete` (`-d`) if you're sure you want to replace everything.

## 💻 Command line options

ListPorter is a command-line tool. Run it from a terminal or command prompt. ListPorter also writes detailed logs, `--help` (`-h`) shows where they are.

```
ListPorter [-s <address>[:<port>]] -t <token> [-l <library>] -i <path> [options]
```

### Mandatory arguments

- **`-t <token>`, `--token <token>`**   
  Plex authentication token. Required to interact with your Plex server. To find out your token, see [Plex's guide](https://support.plex.tv/articles/204059436-finding-an-authentication-token-x-plex-token/).

  If you want to upload playlists for a specific [Plex Home user](https://support.plex.tv/articles/203815766-what-is-plex-home/), **you must use the access token associated with that user**, not the admin account. Refer to [this FAQ entry](FAQ.md#can-i-import-a-playlist-directly-to-a-specific-plex-home-user-instead-of-the-mainadmin-account) for detailed steps on obtaining a Plex Home user token.

>[!CAUTION]
>You should never share your Plex token with anyone!

- **`-i <path>`, `--import <path>`**   
  Path to a single `.m3u` or `.m3u8` file, or a directory containing playlist files to import.

### Server options

- **`-s <address>[:<port>]`, `--server <address>[:<port>]`**   
  Plex server address. If you leave this out, ListPorter uses `127.0.0.1` (the computer it is running on). You only need to add a port if your server doesn't use the default of 32400 (e.g. `192.168.1.10:32401`).

  You can also prefix with `https://` or `http://` to specify the connection type (default is `http`).

>[!NOTE]
>If Plex is configured to require secure connections (under Settings > Network) then plain `http://` connections will fail, so use `https://` instead.

### Library options

- **`-l <library>`, `--library <library>`**  
  Optional Plex music library ID. If your Plex server has only one music library, ListPorter will automatically detect and use it. If your server has multiple music libraries, ListPorter will list each library with its ID and name and ask you to change your command line to specify which one to use.

### Playlist sync options

These options will remove playlists from your Plex server under specific conditions.

Only playlists meeting **all** of the following criteria will ever be deleted:

- The playlist is manual, not smart/dynamic.
- The playlist contains audio tracks only.
- The playlist belongs entirely to the selected music library.

The selected library is either the library specified with `--library` or, when this is not supplied, the single music library automatically detected by ListPorter.

No other content, such as music files, metadata or non-matching playlists, is modified or removed.

- **`-d`, `--delete`**   
  Deletes all existing playlists in the specified Plex music library before importing any new ones. Nothing is deleted if none of the playlist files can be loaded (for example a wrong `--base-path`). The playlists imported afterwards get new IDs, so anything linked to the old ones (such as Sonos) will need linking again.

- **`-m`, `--mirror`**   
  Mirrors Plex playlists to match the imported `.m3u` files. Any Plex playlists not represented in the imported list will be removed. 

> [!CAUTION]
> Be careful when using `--mirror` with a single file: this will cause all other playlists in the library to be removed, keeping only the one you provided.

### Path rewriting options

⚠️ **Most people won't need any of these options.** If your music is organised as `artist/album/track` both in your playlists and on your Plex server, ListPorter handles differences in drive letters, top-level folders and slashes for you.

In some cases, however, that isn't enough, for example if your Plex server uses a different folder structure from your playlists. ListPorter first looks for an exact match on each file path, then tries fuzzy matching on the last three parts (artist, album and file name). If neither works, these options let you rewrite the paths so that they match exactly.

**Fuzzy matching is automatically disabled when using `-f` (`--find`) or `-b` (`--base-path`), as these options explicitly rewrite how paths are interpreted.** Other options, including `-w` (`--windows`) and `-u` (`--unix`), do not disable it.

These options don't modify the playlist files themselves. They only affect how paths are interpreted during import.

- **`-u`, `--unix`, `--linux`**   
Force playlist paths to use forward slashes (`/`), often required for Plex servers running on Unix (Linux), macOS, or a NAS. This does not affect any path set using `--base-path`.

- **`-w`, `--windows`**   
Force playlist paths to use backslashes (`\`), as used by Plex servers on Windows. This does not affect any path set using `--base-path`.

- **`-f <text>`, `--find <text>`**   
Searches for a substring in each song's file path. Intended for use with `--replace` to rewrite paths. Matching is case-insensitive and only one `--find` string is supported per run. Paths set using `--base-path` will not be searched.

> [!IMPORTANT]
> If you're also using `--unix` or `--windows`, the slash conversion happens before the search-and-replace step. Be sure your `--find` value uses the correct slash style for matching.

- **`-r <text>`, `--replace <text>`**   
Replaces matched text from `--find` with this new value. If `--find` is used and there is no `--replace` value, then it will be assumed to be blank and the matching string will be removed. Paths set using `--base-path` will not be affected.

- **`-b <path>`, `--base-path <path>`**   
Specifies a base path to prepend to all playlist entries. This is useful when your .m3u playlists contain relative paths (e.g. `./music/track.mp3`). If a track's path starts with `./` or `.\` then the leading dot will be removed before applying the base path. Paths that start with `../` are not resolved; to drop the `../` use `--find "../"` on its own (in Windows, `--find ..\` without quotes if your playlists use backslashes).
  
  The base path is applied after all other rewriting options (such as `--find`/`--replace` or `--unix`/`--windows`) and will affect all playlists in the current run.

- **`-x`, `--exact-only`**   
Disables fuzzy matching, so only exact, case-insensitive path matches are used (unless you also use `-fm`). Use this if you want full control and are relying on exact paths or the path rewriting options above.

- **`-fm`, `--fallback-match`**  
Enables fallback matching. This is an optional last-resort strategy which may be useful when the path and filename of a track in your playlist cannot be matched with anything in Plex. 

  When enabled, ListPorter will attempt exact and fuzzy matching first and, if there is no result, will attempt to locate a song in your Plex library that has the same duration, title and artist. If that finds nothing, it makes a second, less strict attempt using only the duration and the title, ignoring the artist.

>[!NOTE]
> - Basic playlists (without the `#EXTINF` lines) cannot use this option.
> - If more than one track has the same duration, same title and same artist then ListPorter will pick the one that was most recently added, which tends to favour remasters and re-releases.
> - You can combine this option with the path rewriting, fuzzy matching and even `--exact-only`.
> - Plex does not keep the same track twice in a playlist. If several entries in your playlist are matched to the same Plex track, then these duplicates will not be mirrored on Plex. As a result, ListPorter will see the playlist as different every run (instead of reporting it as up-to-date) and will rebuild it every time.
> - During testing, fallback matching produced a perfect match for over 95% of a music library and a poor match for at most about 1% (1 in 100). Results on your own library will vary.

### Other options

- **`-k`, `--update`**  
  Instructs Plex to update or scan the specified library before ListPorter starts importing playlists. This ensures any new songs you've added to your Plex library are recognised and indexed *before importing*. Without this, your playlists might reference new tracks Plex hasn't scanned yet, which can cause errors during import.

>[!NOTE]  
>- ListPorter waits for the Plex library scan to finish before importing playlists. The time this takes depends on your library size and number of changes. There will also be a short 5-10 second delay between Plex finishing the scan and ListPorter continuing.
>- Non-admin (Plex Home) users cannot trigger a library scan. This is a restriction enforced by Plex, not ListPorter.

- **`-nc`, `--no-check`**  
  Disables GitHub version checks for ListPorter.
  
  Version checks occur at most once every 7 days. ListPorter connects only to [this URL](https://api.github.com/repos/mrsilver76/listporter/releases/latest) to retrieve version information. No data about you, your music library or your Plex server is shared with the author or GitHub. You can verify this yourself by reviewing `GitHubVersionChecker.cs`.

- **`-v`, `--verbose`**  
  Outputs additional information to the log files to aid in debugging.
  
- **`/?`, `-h`, `--help`**  
  Displays the full help text with all available options, credits and the location of the log files.

## 🧩 How playlists are matched on Plex

The program will only recognise and process playlists on your Plex server that meet all of the following criteria:

1. All items in the playlist must be audio. Playlists containing video or mixed content are ignored.
2. The playlist is manual, not a smart/dynamic playlist.
3. All audio tracks in the playlist belong to the selected music library.

These rules apply to all playlist-related operations, including `--mirror` and `--delete`.

>[!NOTE]
>The program will only report the number of playlists that meet these criteria, not the total number of playlists on your Plex server. If a playlist doesn't appear or isn't deleted/modified as expected, it likely does not meet one or more of these conditions.

## ❓ Frequently Asked Questions

See [FAQ.md](FAQ.md)

## 🛟 Questions/problems?

Please raise an issue at https://github.com/mrsilver76/listporter/issues.

## 💡 Future development

ListPorter currently meets the needs it was designed for, and no major new features are planned. If you have ideas, please submit a [feature request](https://github.com/mrsilver76/listporter/issues).

## 📝 Attribution

- Plex is a registered trademark of Plex, Inc. This tool is not affiliated with or endorsed by Plex, Inc.
- Music & multimedia icon by paonkz - Flaticon (https://www.flaticon.com/free-icons/music-and-multimedia)
- With thanks to https://www.plexopedia.com/plex-media-server/api/ for Plex API documentation.

## 🕰️ Version history

See [CHANGELOG.md](CHANGELOG.md)