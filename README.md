# Imnita Intros

An independent Jellyfin **12.4** server plugin for local MP4 cinema prerolls. It works through Jellyfin's intro provider interface, including clients with Moonfin Cinema Mode. No separate client plugin, external service or media upload is required. This is a community project, unaffiliated with Jellyfin and Moonfin.

## Upgrading to Imnita Intros 1.3

In Jellyfin Dashboard → Plugins → Repositories, edit the existing entry. Set its name to **Imnita Intros** and use the manifest URL below. Avoid duplicate entries. Back up your plugin configuration before updating. Run Update Plugins and restart Jellyfin normally.

The plugin ID is unchanged. The active assembly is `Imnita.Intros.dll`. On first load, the plugin imports the previous XML into `plugins/configurations/Imnita.Intros.xml` if that destination is absent. It leaves the original file for rollback. Verify your clip count and calendar before saving.

Search the Jellyfin log for `Imnita.Intros.Plugin`. The startup line reports the running version. When multiple copies load, the new provider and settings edits pause. If prompted, allow updates to finish and restart normally once more. During shutdown, verified versions 1.0 through 1.2.1 move to versioned backups beside the plugins directory. The plugin checks the folder contents, manifest and DLL fingerprint before moving anything. It never replaces a backup. If cleanup is skipped, stop Jellyfin and move only confirmed obsolete plugin directories outside the plugins tree. Keep the current plugin, configurations and separate client integrations.

The Overview tab checks for unextracted ZIPs, missing files and new MP4s. Preview a calendar date without changing your server clock or consuming a pick. Use Rotation to search films by filename and edit individual clips. Use Calendar to preview an event or change dates and clip numbers.

On Unraid, extract your media ZIP in the host share and map the share into the Jellyfin container. For example, map `/mnt/user/prerolls` to `/prerolls`. Keep these paths distinct. The plugin only reads MP4s and does not extract archives.

## Install and update

1. In Jellyfin Dashboard → Plugins → Repositories, add **Imnita Intros** with this manifest URL.

   ```text
   https://raw.githubusercontent.com/Shedlow/Imnita-Intros/main/manifest.json
   ```

2. Open Catalog, install **Imnita Intros** and disable other preroll providers such as Local Intros. Restart Jellyfin. Keep the old plugin configuration for rollback.
3. Place individual MP4 files in a dedicated folder readable by Jellyfin. The default path inside the server or container is `/prerolls`. A read-only mount works. No videos are included. Keep reels, test files and ZIPs outside this folder.
4. In My Plugins → Imnita Intros set the server folder and click **Save & scan**. Check the count, select your everyday clips and save. Rescan after adding or replacing files. The scanner uses top-level MP4s, skips symlinks, dot files and Weave review reels, reuses Jellyfin items by path and registers missing videos. It never deletes files or existing library items.
5. In the client enable Cinema Mode and, if available, the episode option. Start a film from the beginning. Test a fresh episode and autoplay separately. Clients control whether they request intros.

Leave the repository enabled for updates. Check the plugin dashboard and restart when requested by Jellyfin. To roll back, disable Imnita Intros, re-enable the previous provider and restart. A manual install is also possible by extracting the release ZIP into its own folder under the Jellyfin plugins directory.

## Rescanning and browser playback in 1.5

* **Overview → Save & scan** saves changes and reads new or changed files. **Rescan files** rereads the saved folder and asks Jellyfin to refresh media properties for every eligible MP4, one at a time. Finish copying the entire set first. Save or discard pending edits before rescanning.
* Files with the same name keep their rotation settings. Renames count as removals and additions. Check the summary and review any new defaults. Missing entries leave the rotation. An empty or unreadable folder does not replace the saved list. Nothing is deleted from disk. A newly added file with a failed probe is disabled for review.
* Open **Rotation** for duration, resolution, frame rate, codecs and size. **Edit** shows profile, level, pixel format, sample rate and average bitrate when available. Use **Needs a check** for stale files, short clips and uncertain formats.
* **Potential issues** lists filenames, durations, reasons and a link to the matching clip. A warning for less than five seconds takes priority over a small margin between five and 5.5 seconds. You can rescan directly from this tab. The list includes disabled clips and does not change their settings.
* **Direct Play likely** means this browser reports probable support for the indicated H.264 and AAC combination. **Preview** fetches the original MP4 and uses the browser's video player. **Original played here** requires reaching the end without seeking. Results apply to this browser and clear when the settings reload. Neither check can guarantee streaming performance, server policy, audio output or a particular client's queue transition.
* Moonfin 3.1.1 can [ignore completion before five seconds](https://github.com/Moonfin-Client/Moonfin-Core/blob/3.1.1/packages/playback_core/lib/src/playback_manager.dart#L1663-L1667). For normal speed, allow at least 5.5 seconds. The warning is advisory and never changes the rotation.

## Playback controls in 1.4

Open **Playback → Use recommended settings**, review the changes and save. This preset enables movies and TV rules, assigns a library named Anime, skips saved progress, and sets the rapid switching and series timers to 20 seconds and 90 minutes. It leaves the global switch, metadata terms, other library overrides and calendar alone. Timers are optional. Upgrading keeps the existing series duration and starts with rapid switching off.

* Enabled movie and episode rules default to **Skip saved progress**. Jellyfin provides the viewer and item to the intro provider. A saved position can also suppress an explicit restart from the beginning. **Unwatched only** additionally skips completed titles. **Every request** still respects timers and requires a client request.
* Libraries come from Jellyfin and are linked by ID. Choose **Anime** to follow the anime rule, or choose a specific rule directly. Optional anime metadata uses exact tags or genres on the item, series or season. Specific library rules beat anime and media defaults. Overlapping explicit rules use Off, Unwatched only, Skip saved progress, then Every request in order.
* **Why did it skip?** counts decisions in memory. It cannot see requests omitted by the client. The counters contain no usernames or viewing history. **Rotation → Preview** downloads the original short MP4 to the browser without making a selection or starting a reported playback session.
* Keep other preroll providers disabled. Episode segment skipping is separate. This plugin does not create a second stream, prefetch the feature, change transcoding or write user progress. Clients control queue transitions and buffering.

## Selection

* Calendar windows take priority, then optional metadata matches, then everyday. If nothing qualifies playback continues without a preroll. Disable **On** to exclude a file everywhere. Disable only **Everyday** to reserve a file for specific events or matches.
* Sydney local dates include the entire end day. Annual windows use MM-DD. Christmas runs December 1–28, New Year runs December 29–January 4. YYYY-MM-DD entries are one-off dates. Review moving holidays and fixtures annually. Add your own F1 and NRL windows when dates are confirmed.
* Calendar entries refer to filename numbers, for example `07-evergreen.mp4`. Scan defaults for the numbered 50-look collection enable everyday rotation for 01–06, 25 and 28–50. Other filenames can be managed with the same switches. Review defaults before use with another collection.
* Library matching is off by default. It uses exact case-insensitive tags, genres and studios on the media item and, for episodes, the season and series. Commas separate alternatives. It does not read client-side or editor tags.
* The last five distinct selections per viewer are avoided when possible. A small pool progressively allows the oldest pick. Weights 1–100 apply after recent picks are excluded. Set history to 0 for independent weighted draws.
* The same-series timer is off by default. Set a cooldown in minutes to skip further intro requests for that series until a long enough gap. Each series has its own timer per viewer, bounded to 128 recent series. The rapid switching timer covers all eligible requests for the viewer and restarts with each one. Both are request-based approximations.
* Selections and cooldowns are held in memory and reset on server restart. Counts measure selections, not confirmed plays. Repeated requests from one client can advance rotation more than once.

## Development

Use the .NET 10 SDK and Python 3. Run from the repository root.

```sh
dotnet run --project tests -c Release
node tests/browser-check.mjs
dotnet build src -c Release
python3 package.py
```

For a release, bump the four-part version in the project, run the commands, commit the updated manifest and publish the generated ZIP as a GitHub release asset on the corresponding v-prefixed tag. Keep the plugin GUID stable.
