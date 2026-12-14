# Imnita Intros

An independent Jellyfin **12.4** server plugin for local MP4 cinema prerolls. It works through Jellyfin's intro provider interface, including clients with Moonfin Cinema Mode. No separate client plugin, external service or media upload is required. This is a community project, unaffiliated with Jellyfin and Moonfin.

## Upgrading from Moonfin Intros 1.0

Imnita Intros keeps the original plugin ID, configuration filename and repository URL. Update in place and restart Jellyfin. Keep the existing repository and configuration.

### Startup diagnostics

From 1.2.1.0, search the Jellyfin log for `Moonfin.Intros.Plugin`. A normal start reports the running version and a single loaded copy at Information level. A warning lists duplicate versions and pauses the new provider. Check shutdown messages for completed moves. Jellyfin's own “Plugin updated” message describes the installed package. Check the next startup for the version actually loaded.

### Automatic recovery in 1.2

Back up your existing `plugins/configurations/Moonfin.Intros.xml` before upgrading. Install the update, restart Jellyfin, and open the new Imnita Intros page. If it reports old versions, let plugin updates finish and restart Jellyfin normally once more. Avoid editing settings through older pages during the upgrade.

The plugin checks for the original public releases in `Moonfin Intros_1.0.0.0`, `Imnita Intros_1.1.0.0` and (from 1.2.1.0) `Imnita Intros_1.2.0.0`. On graceful shutdown it rechecks the manifest ID, name, version, DLL SHA-256 and folder contents. Verified folders move beside the plugins directory as `Imnita-Intros-backup-<version>`. Backups are retained. This migration never restarts Jellyfin, replaces a backup or removes media. Fresh installs need no migration.

The new dashboard pauses edits and the new provider skips selection while another copy is loaded. If the warning persists after a normal restart, check the latest startup log for multiple `Loaded assembly Moonfin.Intros` entries. A forced stop, read-only mount, modified package, extra files, symlink or existing backup can prevent the move. Stop Jellyfin and back up any confirmed obsolete directory outside the plugin tree manually. Keep the current DLL, configuration and separate Moonfin Server plugin. For rollback, stop Jellyfin, move the current package outside plugins and restore exactly one backup under its original folder name along with its matching settings.

The Overview tab checks for unextracted ZIPs, missing files and new MP4s. Preview a calendar date without changing your server clock or consuming a pick. Use Rotation to search films by filename and edit individual clips. Use Calendar to preview an event or change dates and clip numbers.

On Unraid, extract your media ZIP in the host share and map the share into the Jellyfin container. For example, map `/mnt/user/prerolls` to `/prerolls`. Keep these paths distinct. The plugin only reads MP4s and does not extract archives.

## Install and update

1. In Jellyfin Dashboard → Plugins → Repositories, add **Imnita Intros** with this manifest URL.

   ```text
   https://raw.githubusercontent.com/Shedlow/Moonfin-Intros/main/manifest.json
   ```

2. Open Catalog, install **Imnita Intros** and disable other preroll providers such as Local Intros. Restart Jellyfin. Keep the old plugin configuration for rollback.
3. Place individual MP4 files in a dedicated folder readable by Jellyfin. The default path inside the server or container is `/prerolls`. A read-only mount works. No videos are included. Keep reels, test files and ZIPs outside this folder.
4. In My Plugins → Imnita Intros set the server folder and click **Save & scan**. Check the count, select your everyday clips and save. Rescan after adding or replacing files. The scanner uses top-level MP4s, skips symlinks, dot files and Weave review reels, reuses Jellyfin items by path and registers missing videos. It never deletes files or existing library items.
5. In the client enable Cinema Mode and, if available, the episode option. Start a film from the beginning. Test a fresh episode and autoplay separately. Clients control whether they request intros.

Leave the repository enabled for updates. Check the plugin dashboard and restart when requested by Jellyfin. To roll back, disable Imnita Intros, re-enable the previous provider and restart. A manual install is also possible by extracting the release ZIP into its own folder under the Jellyfin plugins directory.

## Selection

* Calendar windows take priority, then optional metadata matches, then everyday. If nothing qualifies playback continues without a preroll. Disable **On** to exclude a file everywhere. Disable only **Everyday** to reserve a file for specific events or matches.
* Sydney local dates include the entire end day. Annual windows use MM-DD. Christmas runs December 1–28, New Year runs December 29–January 4. YYYY-MM-DD entries are one-off dates. Review moving holidays and fixtures annually. Add your own F1 and NRL windows when dates are confirmed.
* Calendar entries refer to filename numbers, for example `07-evergreen.mp4`. Scan defaults for the numbered 50-look collection enable everyday rotation for 01–06, 25 and 28–50. Other filenames can be managed with the same switches. Review defaults before use with another collection.
* Library matching is off by default. It uses exact case-insensitive tags, genres and studios on the media item and, for episodes, the season and series. Commas separate alternatives. It does not read client-side or editor tags.
* The last five distinct selections per viewer are avoided when possible. A small pool progressively allows the oldest pick. Weights 1–100 apply after recent picks are excluded. Set history to 0 for independent weighted draws.
* The same-series timer is off by default. Set a cooldown in minutes to skip further intro requests for that series until a long enough gap. A different series or movie ends that run. This is a request-based approximation, not an autoplay detector.
* Selections and cooldowns are held in memory and reset on server restart. Counts measure selections, not confirmed plays. Repeated requests from one client can advance rotation more than once.

## Development

Use the .NET 10 SDK and Python 3. Run from the repository root.

```sh
dotnet run --project tests -c Release
dotnet build src -c Release
python3 package.py
```

For a release, bump the four-part version in the project, run the commands, commit the updated manifest and publish the generated ZIP as a GitHub release asset on the corresponding v-prefixed tag. Keep the plugin GUID stable.
