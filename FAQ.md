# ListPorter Frequently Asked Questions

Getting started and running the tool

- [I'm struggling to understand how to run or configure ListPorter. What should I do?](#im-struggling-to-understand-how-to-run-or-configure-listporter-what-should-i-do)
- [Can I just double-click on this program from Windows Explorer and it run?](#can-i-just-double-click-on-this-program-from-windows-explorer-and-it-run)
- [Can I run this on a headless Linux server or NAS?](#can-i-run-this-on-a-headless-linux-server-or-nas)

Configuration and command line options

- [Can I import a playlist directly to a specific Plex Home user instead of the main/admin account?](#can-i-import-a-playlist-directly-to-a-specific-plex-home-user-instead-of-the-mainadmin-account)
- [What does the `--mirror` option do exactly?](#what-does-the---mirror-option-do-exactly)
- [I'm using `--windows` or `--unix`. Why isn't `--find` matching?](#im-using---windows-or---unix-why-isnt---find-matching)
- [Can ListPorter match tracks when the file names are different?](#can-listporter-match-tracks-when-the-file-names-are-different)

Logging and debugging

- [Where are the logs stored? What do they show?](#where-are-the-logs-stored-what-do-they-show)
- [I'm getting an error about fuzzy matching conflicts](#im-getting-an-error-about-fuzzy-matching-conflicts)
- [Why do I see a warning that some playlist files weren't uploaded?](#why-do-i-see-a-warning-that-some-playlist-files-werent-uploaded)
- [Why do I see a warning that some items failed to match the Plex database?](#why-do-i-see-a-warning-that-some-items-failed-to-match-the-plex-database)
- [Why am I being asked to pick a music library?](#why-am-i-being-asked-to-pick-a-music-library)

Plex interaction and playlist behaviour

- [Does this overwrite existing playlists in Plex?](#does-this-overwrite-existing-playlists-in-plex)
- [Why does the tool clear the contents of existing playlists instead of deleting and recreating them?](#why-does-the-tool-clear-the-contents-of-existing-playlists-instead-of-deleting-and-recreating-them)

---

## I'm struggling to understand how to run or configure ListPorter. What should I do?

ListPorter is a command-line tool, so some familiarity with using a terminal or command prompt is expected. If you're new to this, you can ask tools like [ChatGPT](https://chat.openai.com/), [Gemini](https://gemini.google.com/), [Claude](https://claude.ai/) or [Copilot](https://copilot.microsoft.com/) to walk you through the process in simple terms. You'll need your Plex token and, if your server has more than one music library, the numeric ID of the one you want. These can be found via your Plex Web interface.

Here's a good starting prompt you can use (adjust as needed):

>_I'm using [Windows/macOS/Linux] and I want to use ListPorter to import my M3U playlists into Plex. Here's the link to the project: https://github.com/mrsilver76/listporter. Please guide me step-by-step as if I'm new to the command line. Don't ask for my Plex token._

AI tools can be confidently wrong, so check any commands before you run them.

>[!CAUTION]
>If you're sharing content with AI tools, make sure you remove or redact your Plex token, IP addresses or any other sensitive information.

## Can I just double-click on this program from Windows Explorer and it run?

The program expects a number of command line arguments to run, so double-clicking on it in Explorer will not work.

However, you can set it up in a few steps:

1. Place `ListPorter-x.x.x-win-x64.exe` wherever you would like to store it.
2. Right-click on it, select "Show more options" (Windows 11 only) and then "Create shortcut".
3. Right-click on the new shortcut and select "Properties".
4. In the text box labelled "Target" add the arguments you want to use to the end of the string. Full details of all the arguments are documented [here](README.md#-command-line-options).
5. Click on "OK".
6. To run, double-click on the shortcut. You can rename this to something more useful and move it elsewhere if you'd like.
7. Once ListPorter has finished running, the pop-up window will close automatically, so check the log file to see what happened.

## Can I run this on a headless Linux server or NAS?
Yes. ListPorter is a command-line application, so it runs on a headless Linux server or NAS as long as the [.NET 10.0 runtime](https://dotnet.microsoft.com/en-us/download/dotnet/10.0/runtime) is installed and the binary has execute permissions.

If your NAS supports Docker, some people have reported getting it running inside a .NET container.

## Can I import a playlist directly to a specific Plex Home user instead of the main/admin account?

Yes, but only by using the individual Plex Home user's access token.

[Plex Home](https://support.plex.tv/articles/203815766-what-is-plex-home/) allows you to create a group of users who all use Plex together on the same server, typically a family living in the same household. Each Plex Home user can have their own personalised libraries, watch history, and playlists. Unlike separate Plex accounts, Plex Home users exist under a single main/admin account, so playlists you import appear under the admin account unless you use the user's token.

### How to import playlists for a specific Plex Home user

1. Make sure you already have your [Plex admin token](https://support.plex.tv/articles/204059436-finding-an-authentication-token-x-plex-token/).
2. Find your server's client identifier by visiting [https://plex.tv/api/resources?X-Plex-Token=ABCD](https://plex.tv/api/resources?X-Plex-Token=ABCD), replacing `ABCD` with your Plex admin token.
3. Locate your server and note its `clientIdentifier`.
4. Get the Plex Home user's access token by visiting [https://plex.tv/api/servers/WXYZ/shared_servers?X-Plex-Token=ABCD](https://plex.tv/api/servers/WXYZ/shared_servers?X-Plex-Token=ABCD), replacing `WXYZ` with your `clientIdentifier` and `ABCD` with your Plex admin token.
5. Plex Home users may have blank `username` and `email` fields, so you will need to use the `userID` to identify the correct user.
    - To find out what the `userID` is for a user, go to **Settings > Plex Home**, select the user and the `userID` is the last number in the URL.

Once you have that user's token, run ListPorter as you would normally with `-t` (`--token`) and the user's token.

>[!NOTE]
>Non-admin (Plex Home) users cannot use the `-k` (`--update`) option to force a library refresh. This is a restriction enforced by Plex, not ListPorter.

## What does the `--mirror` option do exactly?
When enabled, `--mirror` will remove any Plex playlists that are not represented in the M3U files you're importing. Use it to keep your Plex playlists in sync with an external source, such as a local music manager or export directory. Mirroring is one-way only. You cannot use this tool to export changes you've made to your playlists in Plex.

> [!CAUTION]
> Be careful when using `--mirror` with a single file: this will cause all other playlists in the library to be removed, keeping only the one you provided.

## I'm using `--windows` or `--unix`. Why isn't `--find` matching?
The `--windows` and `--unix` options change all slashes in the song paths before `--find` and `--replace` run. This means that if your `--find` string uses the original slash style (e.g., backslashes on Windows), it won't match the transformed path.

For example, say your M3U contains:
```
D:\Content\Tunes\Faithless\Reverence\06 Insomnia.mp3
```

If you run the tool with:
```
--unix --find "D:\Content" --replace "/mnt/media"
```
then `--unix` first changes the path to:
```
D:/Content/Tunes/Faithless/Reverence/06 Insomnia.mp3
```
So the `--find` string `"D:\Content"` doesn't match `"D:/Content"`.

### Correct usage

Use forward slashes in the `--find` string to match the slash transformation:
```
--unix --find "D:/Content" --replace "/mnt/media"
```

This changes the path to:

```
/mnt/media/Tunes/Faithless/Reverence/06 Insomnia.mp3
```

## Can ListPorter match tracks when the file names are different?

Yes, the `-fm` (`--fallback-match`) option tells ListPorter to try matching on the information stored in the playlist if exact and fuzzy matching fail.

Extended playlists typically store the track duration, artist and title in an `#EXTINF` line. For example:
```
#EXTINF:527,Faithless - Insomnia
D:\Content\Tunes\Faithless\Reverence\06 Insomnia.mp3
```
When this option is enabled and exact or fuzzy matching fails, ListPorter will search through your entire Plex library looking for a track by `Faithless`, called `Insomnia` with a duration of approximately `527` seconds (+/- 1 second). If it finds a match it will use that for your playlist. If it finds more than one, for example the same track on an album and on a compilation, it uses the one most recently added to Plex, which may not be the version you wanted.

If nothing matches, ListPorter makes a second, less strict attempt using only the duration and the title, ignoring the artist. Matches of this kind are marked in the log as `title only, artist not checked, least strict`.

### When it won't match

- The title is written differently. `Get Lucky (feat. Pharrell Williams)` and `Get Lucky` are different titles. Capital letters, punctuation, accents, `&` and `and` don't matter, but other differences in the title do.
- The duration is more than 1 second out, for example with a different edit of the song.
- There is no `#EXTINF` line, or its duration is missing or zero.

Tracks matched this way are written to the log with the Plex file they were matched to, so it's worth looking in there the first time you use it. Tracks that can't be matched are logged with the `#EXTINF` text as well as the path, so you can see what ListPorter searched for.

## Where are the logs stored? What do they show?

The logs are more detailed than what you see on screen. They help with debugging, so if you raise an issue, please be prepared to share them. 

`ListPorter -h` shows where the logs are. Typically they are in:

- **Windows:** `C:\Users\YourName\AppData\Roaming\ListPorter\Logs`
- **Linux:** `/home/YourName/.config/ListPorter/Logs`
- **macOS:** `/Users/YourName/Library/Application Support/ListPorter/Logs`

Logs older than 14 days are deleted every time the program runs.

>[!NOTE]
>The Plex token and Machine ID are automatically censored in all log files.

<a name="fuzzy"></a>

## I'm getting an error about fuzzy matching conflicts

This error happens when ListPorter finds multiple tracks in your Plex library with the same artist and album folders and the same file name. Typically, this means you have duplicate files that differ only in the initial part of their folder path.

For example, you might have the following two files in your Plex library:
```
C:\Users\MrSilver76\Music\Faithless\Reverence\06 Insomnia.mp3
D:\Content\Tunes\Faithless\Reverence\06 Insomnia.mp3
```
Fuzzy matching ignores everything before the `Faithless` folder, so if it sees a playlist referencing `Faithless\Reverence\06 Insomnia.mp3` (or `Faithless/Reverence/06 Insomnia.mp3`), it cannot safely decide which of the two tracks above to match. To prevent mistakes, ListPorter reports an error and stops.

### How to fix it

1. ListPorter should show you the conflicting tracks, and the details are also in the logs.
2. Locate and either remove, rename, or move the tracks so they are no longer duplicates.
   - Alternatively, use `--find`, `--replace`, and optionally `--base-path` to rewrite the folder paths so they match what Plex expects.
3. Once duplicates are resolved or paths corrected, run ListPorter again. Fuzzy matching should work normally.

<a name="duplicate"></a>

## Why do I see a warning that some playlist files weren't uploaded?

When looking up playlists on Plex and matching them to `m3u` files you're trying to upload, ListPorter uses the playlist title. This usually works but, if two or more playlists have the same title, then ListPorter cannot reliably tell which `m3u` matches to which playlist already on Plex.

Rather than let the contents of each `m3u` overwrite the playlist on Plex with the same title, it uploads the first one and then skips the rest.

To fix this, give every playlist you upload a unique name. The playlist title comes from the `#PLAYLIST:` line in the `m3u` file. If there is no such line, the filename (minus the extension) is used instead.

<a name="tracks"></a>

## Why do I see a warning that some items failed to match the Plex database?

This warning appears when ListPorter can't link some playlist items to tracks in Plex because their file paths don't match closely enough. For example, Plex might store a file as:
```
/media/music/Artist/Album/Track.mp3
```
but your playlist refers to it as:
```
D:\Music\Artist\Album\Track.mp3
```

### How matching works

- ListPorter first checks Plex directly for an exact match.
- If none is found, it uses automatic fuzzy matching (assuming the path ends with `artist/album/track` or `artist\album\track`).
- If these components differ substantially, or are missing, the match will fail.
- If you use `-fm` (`--fallback-match`), tracks that still fail are matched by the duration and the title and artist, or failing that, by the duration and title only. See [Can ListPorter match tracks when the file names are different?](#can-listporter-match-tracks-when-the-file-names-are-different).

### How to fix it

1. Check your Plex library to make sure the missing tracks are there. If you've only just added them, Plex may not have finished scanning yet.
   - You can either force a scan in Plex before importing, or use `-k` (`--update`) to have ListPorter trigger a Plex rescan automatically.
2. Find out what path Plex expects:
   - Open Plex Web.
   - Navigate to one of the problematic tracks.
   - Click the three dots (…) > Get Info.
   - Look under the Files section for the full stored path.
3. Rewrite your playlist paths to match, using:
   - `--find` / `--replace`: search and replace text inside playlist paths. For example, change `D:\Music\` into `/media/music/`.
   - `--unix` / `--windows`: convert between forward slashes (`/`) and backslashes (`\`) to match how Plex has stored paths on different platforms.
   - `--base-path`: prepend a new base folder to playlist entries. Useful if your playlists only store relative paths, or if the root directory differs (e.g. add `/mnt/storage/music/` in front of every entry).

Re-run ListPorter after adjusting. Once the playlist paths align (and Plex has completed scanning), the warnings should disappear.

### Example

Suppose your playlist entry is:
```
D:\Music\Daft Punk\Discovery (2001)\1. One More Time.mp3
```
but Plex has stored it as:
```
/mnt/content/Music/Daft Punk/Discovery (2001)/1. One More Time.mp3
```
You could fix this with:
```
--unix --find "D:/Music/" --replace "/mnt/content/Music/"
```
Fuzzy matching would normally handle this one by itself, as the artist, album and file name are the same. You would only need to rewrite the paths if you had turned fuzzy matching off with `-x`, or if it reported a conflict.

>[!NOTE]
>The `--unix` option first converts all `\` in your playlist paths to `/`. That's why the `--find` argument uses forward slashes (`/`) instead of backslashes (`\`).

<a name="multiplelibraries"></a>

## Why am I being asked to pick a music library?

ListPorter can automatically detect and use your music library when your Plex server has only one.

If your server has multiple music libraries, ListPorter cannot know which one you want to import the playlists into, so you must specify the library using `-l` (or `--library`).

ListPorter displays each library's ID and name. If your current command line is:

```
ListPorter -s localhost -t <token> -i "C:\Playlists"
```
and you want to use library ID `5` then append that to the end to make:

```
ListPorter -s localhost -t <token> -i "C:\Playlists" -l 5
```

## Does this overwrite existing playlists in Plex?
Only if their content has changed. The tool compares the track list in your M3U file with the existing Plex playlist. If they differ, it clears the Plex playlist and re-imports the correct tracks. If they are identical, it skips the update.

## Why does the tool clear the contents of existing playlists instead of deleting and recreating them?

Some external apps and hardware players (such as Sonos) reference Plex playlists by their unique internal ID. If the playlist is deleted and recreated, it gets a new ID, which can break external links or integrations. Clearing and refilling the playlist keeps its ID, so those links keep working.

