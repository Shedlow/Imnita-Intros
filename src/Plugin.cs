using MediaBrowser.Common.Configuration;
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
namespace Moonfin.Intros;

public class Settings : BasePluginConfiguration
{
    public string Folder { get; set; } = "/prerolls";
    public string Zone { get; set; } = "Australia/Sydney";
    public bool Enabled { get; set; } = true;
    public bool Movies { get; set; } = true;
    public bool Episodes { get; set; } = true;
    public bool Matching { get; set; }
    public int Cooldown { get; set; }
    public int History { get; set; } = 5;
    public Clip[] Clips { get; set; } = [];
    public Occasion[] Events { get; set; } = Collection.Calendar();
}

public sealed class Plugin : BasePlugin<Settings>, IHasWebPages
{
    public static Plugin Instance { get; private set; } = null!;
    public Rotation Selector { get; } = new();
    public override Guid Id => Guid.Parse("60ea8eac-69a5-4263-a34e-8108e9c34028");
    public override string Name => "Imnita Intros";
    public override string Description => "Local cinema prerolls with a seasonal calendar and per-viewer rotation.";
    public Plugin(IApplicationPaths paths, IXmlSerializer xml):base(paths,xml) => Instance=this;
    public IEnumerable<PluginPageInfo> GetPages() => [
        new() { Name="MoonfinIntros", EmbeddedResourcePath="Moonfin.Intros.settings.html" }
    ];
}

public sealed class Provider(ILogger<Provider> log) : IIntroProvider
{
    public string Name => "Imnita Intros";
    public Task<IEnumerable<IntroInfo>> GetIntros(BaseItem item, User user)
    {
        try
        {
            var p=Plugin.Instance;
            var cfg=p.Configuration;
            if (cfg.Enabled && ((item is Movie && cfg.Movies) || (item is Episode && cfg.Episodes)))
            {
                var now=DateTimeOffset.UtcNow;
                var day=DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(now,TimeZoneInfo.FindSystemTimeZoneById(cfg.Zone)).DateTime);
                var ep=item as Episode;
                var tags=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                if (cfg.Matching)
                    foreach (var source in new BaseItem?[]{item,ep?.Series,ep?.Season})
                        if (source!=null)
                            tags.UnionWith(source.Tags.Concat(source.Genres).Concat(source.Studios));
                var clips=cfg.Clips.Where(c=>c.ItemId!=item.Id && File.Exists(Path.Combine(cfg.Folder,c.File))).ToArray();
                var pool=Rotation.Pool(clips,cfg.Events,day,tags);
                var clip=p.Selector.Pick(pool,user.Id,ep?.SeriesId,now,cfg.Cooldown,cfg.History);
                if (clip!=null)
                    return Task.FromResult<IEnumerable<IntroInfo>>([new IntroInfo { ItemId=clip.ItemId, Path=Path.Combine(cfg.Folder,clip.File) }]);
            }
        }
        catch(Exception ex) { log.LogWarning(ex,"Skipping preroll so playback can continue"); }
        return Task.FromResult(Enumerable.Empty<IntroInfo>());
    }
}

[ApiController, Route("MoonfinIntros"), Authorize(Policy=Policies.RequiresElevation)]
public sealed class IntrosController(ILibraryManager library) : ControllerBase
{
    private static readonly object ScanLock=new();

    [HttpGet("Counts")]
    public ActionResult Counts() => Ok(Plugin.Instance.Selector.Counts());

    [HttpGet("Inventory")]
    public ActionResult Inventory()
    {
        var cfg=Plugin.Instance.Configuration;
        try
        {
            if (!Directory.Exists(cfg.Folder)) return Ok(new { State="Missing" });
            var files=new DirectoryInfo(cfg.Folder).EnumerateFiles().ToArray();
            var names=files.Where(IsClip).Select(f=>f.Name).ToHashSet();
            return Ok(new {
                State="Ready", Files=names.Count,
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

    private static bool IsClip(FileInfo f) =>
        f.Extension.Equals(".mp4",StringComparison.OrdinalIgnoreCase) && f.LinkTarget==null &&
        !f.Name.StartsWith('.') && !f.Name.StartsWith("Weave-",StringComparison.OrdinalIgnoreCase) && f.Length>0;

    [HttpPost("Scan")]
    public ActionResult Scan() => ScanFolder(Plugin.Instance.Configuration);

    [HttpPost("Apply")]
    public ActionResult Apply([FromBody] Settings settings) => ScanFolder(settings);

    private ActionResult ScanFolder(Settings settings)
    {
        lock(ScanLock)
        {
            var p=Plugin.Instance;
            var cfg=settings;
            if (!Path.IsPathFullyQualified(cfg.Folder) || !Directory.Exists(cfg.Folder))
                return BadRequest("Choose a readable absolute directory on the Jellyfin server.");
            var files=new DirectoryInfo(cfg.Folder).EnumerateFiles()
                .Where(IsClip).OrderBy(f=>f.Name).ToList();
            if (files.Count==0) return BadRequest("No MP4s found. Check your server mount.");
            var next=new List<Clip>();
            foreach(var file in files)
            {
                var video=library.FindByPath(file.FullName,false) as Video;
                if (video==null)
                {
                    video=new Video { Id=Guid.NewGuid(), Name=Path.GetFileNameWithoutExtension(file.Name),
                        Path=file.FullName, ProviderIds=new() { ["MoonfinIntros"]=file.Name } };
                    library.CreateItem(video,null);
                }
                var clip=cfg.Clips.FirstOrDefault(c=>c.File==file.Name) ?? Collection.New(file.Name,video.Id);
                clip.ItemId=video.Id;
                next.Add(clip);
            }
            cfg.Clips=next.ToArray();
            p.UpdateConfiguration(cfg);
            return Ok(new { Count=next.Count });
        }
    }
}
