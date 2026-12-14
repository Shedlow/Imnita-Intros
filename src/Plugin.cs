using MediaBrowser.Common.Configuration;
using MediaBrowser.Controller.Providers;
using MediaBrowser.Model.IO;
using MediaBrowser.Model.Entities;
using MediaBrowser.Common.Plugins;
using MediaBrowser.Model.Plugins;
using MediaBrowser.Model.Serialization;
using MediaBrowser.Controller.Library;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Entities.Movies;
using MediaBrowser.Controller.Entities.TV;
using Jellyfin.Database.Implementations.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using MediaBrowser.Common.Api;

[assembly: System.Runtime.InteropServices.Guid("60ea8eac-69a5-4263-a34e-8108e9c34028")]
namespace Imnita.Intros;

[System.Xml.Serialization.XmlRoot("Settings")]
public class ImnitaSettings : BasePluginConfiguration
{
    public string Folder { get; set; } = "/prerolls";
    public string Zone { get; set; } = "Australia/Sydney";
    public bool Enabled { get; set; } = true;
    public bool Movies { get; set; } = true;
    public bool Episodes { get; set; } = true;
    public string MovieMode { get; set; } = "fresh";
    public string EpisodeMode { get; set; } = "fresh";
    public string AnimeMode { get; set; } = "";
    public string AnimeTerms { get; set; } = "";
    public LibraryRule[] LibraryRules { get; set; } = [];
    public bool Matching { get; set; }
    public int SwitchSeconds { get; set; }
    public int Cooldown { get; set; }
    public int History { get; set; } = 5;
    public Clip[] Clips { get; set; } = [];
    public Occasion[] Events { get; set; } = Collection.Calendar();
}

public sealed class Plugin : BasePlugin<ImnitaSettings>, IHasWebPages
{
    public static Plugin Instance { get; private set; } = null!;
    public Rotation Selector { get; } = new();
    public override Guid Id => Guid.Parse("60ea8eac-69a5-4263-a34e-8108e9c34028");
    public override string Name => "Imnita Intros";
    public override string Description => "Local cinema prerolls with a seasonal calendar and per-viewer rotation.";
    public bool Duplicate => AppDomain.CurrentDomain.GetAssemblies().Count(a=>LegacyMigration.IsPlugin(a.GetName().Name))>1;
    public string? Maintenance { get; private set; }
    public Plugin(IApplicationPaths paths, IXmlSerializer xml,
        Microsoft.Extensions.Hosting.IHostApplicationLifetime lifetime, ILogger<Plugin> log):base(paths,xml)
    {
        LegacyMigration.ImportSettings(paths.PluginConfigurationsPath);
        Instance=this;
        lifetime.ApplicationStarted.Register(() =>
        {
            var current=typeof(Plugin).Assembly.GetName();
            var versions=AppDomain.CurrentDomain.GetAssemblies()
                .Select(a=>a.GetName()).Where(a=>LegacyMigration.IsPlugin(a.Name))
                .Select(a=>a.Version).Order().ToArray();
            if (versions.Length>1)
                log.LogWarning("Imnita Intros {Version} started with multiple copies loaded [{Versions}]. This provider and settings edits are paused.",
                    current.Version,string.Join(", ",versions.Select(v=>v?.ToString())));
            else
                log.LogInformation("Imnita Intros {Version} started. Single copy loaded.",current.Version);
            CheckLegacy(false);
        });
        lifetime.ApplicationStopped.Register(() => CheckLegacy(true));
        void CheckLegacy(bool stopping)
        {
            try
            {
                Maintenance=LegacyMigration.Run(paths.PluginsPath,Id,stopping);
                if (Maintenance!=null) log.LogWarning("Imnita Intros {Phase}. {Maintenance}",
                    stopping ? "shutdown" : "startup",Maintenance);
            }
            catch (Exception ex)
            {
                Maintenance="Could not retire an older version. Review the Jellyfin log and folder permissions.";
                log.LogWarning(ex,"Imnita Intros {Phase}. {Maintenance}",stopping ? "shutdown" : "startup",Maintenance);
            }
        }
    }
    public IEnumerable<PluginPageInfo> GetPages() => [
        new() { Name="ImnitaIntrosSettings", EmbeddedResourcePath="Imnita.Intros.settings.html" }
    ];
}

public sealed class Provider(ILogger<Provider> log, ILibraryManager library, IUserDataManager data) : IIntroProvider
{
    public string Name => "Imnita Intros";
    public Task<IEnumerable<IntroInfo>> GetIntros(BaseItem item, User user)
    {
        try
        {
            var p=Plugin.Instance;
            if (p.Duplicate) return Task.FromResult(Enumerable.Empty<IntroInfo>());
            var cfg=p.Configuration;
            if (cfg.Enabled && item is Movie or Episode)
            {
                var now=DateTimeOffset.UtcNow;
                var day=DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(now,TimeZoneInfo.FindSystemTimeZoneById(cfg.Zone)).DateTime);
                var ep=item as Episode;
                var standard=ep==null ? (cfg.Movies ? cfg.MovieMode : "off") : (cfg.Episodes ? cfg.EpisodeMode : "off");
                var rules=cfg.LibraryRules.Length==0 ? Array.Empty<string>() :
                    library.GetCollectionFolders(item).SelectMany(folder=>cfg.LibraryRules
                        .Where(r=>Guid.TryParse(r.Id,out var id) && id==folder.Id).Select(r=>r.Mode)).ToArray();
                var sources=cfg.Matching || (cfg.AnimeMode.Length>0 && cfg.AnimeTerms.Length>0)
                    ? new BaseItem?[]{item,ep?.Series,ep?.Season}.OfType<BaseItem>() : [];
                var anime=cfg.AnimeMode.Length>0 && Playback.Matches(cfg.AnimeTerms,
                    sources.SelectMany(s=>s.Tags.Concat(s.Genres)));
                var mode=Playback.Resolve(standard,cfg.AnimeMode,anime,rules);
                if (mode=="off") { p.Selector.Skip("Rule"); return Task.FromResult(Enumerable.Empty<IntroInfo>()); }
                if (mode!="always")
                {
                    var state=data.GetUserData(user,item);
                    if (!Playback.Allow(mode,state?.PlaybackPositionTicks??0,state?.Played??false))
                    {
                        p.Selector.Skip(state?.PlaybackPositionTicks>0 ? "Progress" : "Watched");
                        return Task.FromResult(Enumerable.Empty<IntroInfo>());
                    }
                }
                var tags=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                if (cfg.Matching)
                    foreach (var source in sources)
                        tags.UnionWith(source.Tags.Concat(source.Genres).Concat(source.Studios));
                var clips=cfg.Clips.Where(c=>c.ItemId!=item.Id && File.Exists(Path.Combine(cfg.Folder,c.File))).ToArray();
                var pool=Rotation.Pool(clips,cfg.Events,day,tags);
                var clip=p.Selector.Pick(pool,user.Id,ep?.SeriesId,now,cfg.Cooldown,cfg.History,cfg.SwitchSeconds);
                if (clip!=null)
                    return Task.FromResult<IEnumerable<IntroInfo>>([new IntroInfo { ItemId=clip.ItemId, Path=Path.Combine(cfg.Folder,clip.File) }]);
            }
        }
        catch(Exception ex) { log.LogWarning(ex,"Skipping preroll so playback can continue"); }
        return Task.FromResult(Enumerable.Empty<IntroInfo>());
    }
}

[ApiController, Route("ImnitaIntros/v2"), Authorize(Policy=Policies.RequiresElevation)]
public sealed class IntrosController(ILibraryManager library, IFileSystem filesystem, ILogger<IntrosController> log) : ControllerBase
{
    private static readonly SemaphoreSlim ScanLock=new(1,1);

    [HttpGet("Health")]
    public ActionResult Health() => Ok(new { Plugin.Instance.Duplicate, Plugin.Instance.Maintenance, Skips=Plugin.Instance.Selector.Skips(), Counts=Plugin.Instance.Selector.Counts() });

    [HttpGet("Libraries")]
    public ActionResult Libraries() => Ok(library.GetVirtualFolders(false)
        .Select(f=>new { Id=f.ItemId, Name=f.Name }).OrderBy(f=>f.Name).ToArray());

    [HttpGet("Counts")]
    public ActionResult Counts() => Ok(Plugin.Instance.Selector.Counts());

    [HttpGet("Inventory")]
    public ActionResult Inventory()
    {
        if (Plugin.Instance.Duplicate) return Conflict();
        var cfg=Plugin.Instance.Configuration;
        try
        {
            if (!Directory.Exists(cfg.Folder)) return Ok(new { State="Missing" });
            var files=new DirectoryInfo(cfg.Folder).EnumerateFiles().ToArray();
            var names=files.Where(IsClip).Select(f=>f.Name).ToHashSet();
            return Ok(new {
                State="Ready", Files=names.Count, Sizes=files.Where(IsClip).ToDictionary(f=>f.Name,f=>f.Length),
                Archives=files.Count(f=>f.Extension.Equals(".zip",StringComparison.OrdinalIgnoreCase)),
                Missing=cfg.Clips.Where(c=>!names.Contains(c.File)).Select(c=>c.File).ToArray(),
                Added=names.Except(cfg.Clips.Select(c=>c.File)).Count()
            });
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return Ok(new { State="Unreadable" });
        }
    }

    // Inspect stored streams only when an administrator opens Rotation. No playback
    // sessions, file probing or network requests are started on the playback path.
    [HttpGet("Details")]
    public ActionResult Details()
    {
        if (Plugin.Instance.Duplicate) return Conflict();
        var cfg=Plugin.Instance.Configuration;
        var rows=new List<object>();
        foreach (var clip in cfg.Clips)
        {
            try
            {
                if (library.GetItemById(clip.ItemId) is not Video video ||
                    video.Path!=Path.Combine(cfg.Folder,clip.File)) continue;
                var file=new FileInfo(video.Path);
                if (!file.Exists || !IsClip(file)) continue;
                var streams=video.GetMediaStreams();
                var v=streams.FirstOrDefault(s=>s.Type==MediaStreamType.Video && !s.IsExternal);
                var a=streams.FirstOrDefault(s=>s.Type==MediaStreamType.Audio && !s.IsExternal);
                rows.Add(new {
                    clip.ItemId, Bytes=file.Length, Ticks=video.RunTimeTicks,
                    Stale=Changed(video,file), Video=v?.Codec, Width=v?.Width, Height=v?.Height,
                    Fps=v?.AverageFrameRate ?? v?.RealFrameRate, Profile=v?.Profile, Level=v?.Level,
                    PixelFormat=v?.PixelFormat, Audio=a?.Codec, AudioProfile=a?.Profile, Channels=a?.Channels, SampleRate=a?.SampleRate
                });
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                log.LogWarning(ex,"Could not read a preroll during inspection");
            }
        }
        return Ok(rows);
    }

    private static bool Changed(Video video,FileInfo file) =>
        video.Size!=file.Length || Math.Abs((video.DateModified-file.LastWriteTimeUtc).TotalSeconds)>1;

    private static bool IsClip(FileInfo f) =>
        f.Extension.Equals(".mp4",StringComparison.OrdinalIgnoreCase) && f.LinkTarget==null &&
        !f.Name.StartsWith('.') && !f.Name.StartsWith("Weave-",StringComparison.OrdinalIgnoreCase) && f.Length>0;

    [HttpPost("Scan")]
    public Task<ActionResult> Scan(CancellationToken token) => ScanFolder(null,token);

    [HttpPost("Rescan")]
    public Task<ActionResult> Rescan(CancellationToken token) => ScanFolder(null,token,true);

    [HttpPost("Apply")]
    public Task<ActionResult> Apply([FromBody] ImnitaSettings settings, CancellationToken token) => ScanFolder(settings,token);

    private async Task<ActionResult> ScanFolder(ImnitaSettings? settings, CancellationToken token, bool full=false)
    {
        if (Plugin.Instance.Duplicate) return Conflict();
        await ScanLock.WaitAsync(token);
        try
        {
            var p=Plugin.Instance;
            var cfg=settings ?? p.Configuration;
            var refreshed=0;
            if (!Path.IsPathFullyQualified(cfg.Folder) || !Directory.Exists(cfg.Folder))
                return BadRequest("Choose a readable absolute directory on the Jellyfin server.");
            var files=new DirectoryInfo(cfg.Folder).EnumerateFiles()
                .Where(IsClip).OrderBy(f=>f.Name).ToList();
            if (files.Count==0) return BadRequest("No MP4s found. Check your server mount.");
            var next=new List<Clip>();
            var oldNames=cfg.Clips.Select(c=>c.File).ToHashSet();
            var problems=new List<string>();
            foreach(var file in files)
            {
                token.ThrowIfCancellationRequested();
                var video=library.FindByPath(file.FullName,false) as Video;
                if (video==null)
                {
                    video=new Video { Id=Guid.NewGuid(), Name=Path.GetFileNameWithoutExtension(file.Name),
                        Path=file.FullName, ProviderIds=new() { ["ImnitaIntros"]=file.Name } };
                    library.CreateItem(video,null);
                }
                if (full || Changed(video,file) || video.RunTimeTicks is null or <=0)
                {
                    try
                    {
                        // Probe one file at a time. Full rescans also cover replacements
                        // that kept exactly the same length and timestamp.
                        var options=new MetadataRefreshOptions(new DirectoryService(filesystem))
                        {
                            MetadataRefreshMode=MetadataRefreshMode.FullRefresh,
                            ImageRefreshMode=MetadataRefreshMode.None,
                            ForceSave=true
                        };
                        await video.RefreshMetadata(options,token);
                        refreshed++;
                        if (video.RunTimeTicks is null or <=0 || video.Size!=file.Length)
                            problems.Add(file.Name);
                    }
                    catch (Exception ex) when (ex is not OperationCanceledException)
                    {
                        log.LogWarning(ex,"Could not inspect {File}",file.Name);
                        problems.Add(file.Name);
                    }
                }
                var saved=cfg.Clips.FirstOrDefault(c=>c.File==file.Name);
                var clip=saved==null ? Collection.New(file.Name,video.Id) : new Clip {
                    File=file.Name, ItemId=video.Id, Enabled=saved.Enabled,
                    Everyday=saved.Everyday, Weight=saved.Weight, Match=saved.Match
                };
                if (saved==null && problems.Contains(file.Name)) clip.Enabled=false;
                next.Add(clip);
            }
            token.ThrowIfCancellationRequested();
            var names=next.Select(c=>c.File).ToHashSet();
            cfg.Clips=next.ToArray();
            p.UpdateConfiguration(cfg);
            return Ok(new { Count=next.Count, Refreshed=refreshed, Added=names.Except(oldNames).ToArray(), Removed=oldNames.Except(names).ToArray(), Problems=problems.ToArray() });
        }
        finally { ScanLock.Release(); }
    }
}
