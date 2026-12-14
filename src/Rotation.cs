namespace Imnita.Intros;

public sealed class Clip
{
    public string File { get; set; } = "";
    public Guid ItemId { get; set; }
    public bool Enabled { get; set; } = true;
    public bool Everyday { get; set; }
    public int Weight { get; set; } = 1;
    public string Match { get; set; } = "";
}

public sealed class Occasion
{
    public string Name { get; set; } = "";
    public string Start { get; set; } = "";
    public string End { get; set; } = "";
    public string Numbers { get; set; } = "";
    public bool Enabled { get; set; } = true;

    public bool Includes(DateOnly date)
    {
        if (!Enabled) return false;
        var start = Start;
        var end = End;
        if (start.Length == 5 && end.Length == 5)
        {
            var md = date.ToString("MM-dd", System.Globalization.CultureInfo.InvariantCulture);
            int a = string.CompareOrdinal(md, start), b = string.CompareOrdinal(md, end);
            return string.CompareOrdinal(start, end) <= 0 ? a >= 0 && b <= 0 : a >= 0 || b <= 0;
        }
        return DateOnly.TryParseExact(start,"yyyy-MM-dd",out var first) &&
            DateOnly.TryParseExact(end,"yyyy-MM-dd",out var last) && first <= date && date <= last;
    }
}

public static class Collection
{
    public static string Number(string file) => file.Split('-')[0].PadLeft(2,'0');
    public static Clip New(string file, Guid id)
    {
        int.TryParse(Number(file), out int n);
        return new Clip { File=file, ItemId=id, Everyday=n is <7 or 25 or >=28,
            Match=n switch {
                29 or 49 => "Formula 1,Formula One,F1",
                25 or 30 or 48 => "NRL,Rugby League,State of Origin",
                43 or 44 or 46 => "Anime",
                38 => "Film Noir,Thriller",
                42 => "Science Fiction,Sci-Fi",
                47 => "Fantasy",
                _ => ""
            }};
    }

    public static Occasion[] Calendar() => [
        new() { Name="Christmas", Start="12-01", End="12-28", Numbers="07, 08, 09, 14" },
        new() { Name="New Year", Start="12-29", End="01-04", Numbers="12, 13" },
        new() { Name="Australia Day", Start="01-26", End="01-26", Numbers="15" },
        new() { Name="Lunar New Year", Start="2027-02-06", End="2027-02-08", Numbers="16" },
        new() { Name="Valentine’s Day", Start="02-14", End="02-14", Numbers="17" },
        new() { Name="St Patrick’s Day", Start="03-17", End="03-17", Numbers="18" },
        new() { Name="Easter", Start="2027-03-26", End="2027-03-29", Numbers="19" },
        new() { Name="Anzac Day", Start="04-25", End="04-25", Numbers="20" },
        new() { Name="Mother’s Day", Start="2027-05-09", End="2027-05-09", Numbers="21" },
        new() { Name="King’s Birthday · NSW", Start="2027-06-14", End="2027-06-14", Numbers="22" },
        new() { Name="Father’s Day", Start="2027-09-05", End="2027-09-05", Numbers="23" },
        new() { Name="AFL Grand Final", Start="2027-10-02", End="2027-10-02", Numbers="24" },
        new() { Name="Labour Day · NSW", Start="2027-10-04", End="2027-10-04", Numbers="23" },
        new() { Name="Diwali", Start="2027-10-29", End="2027-10-29", Numbers="26" },
        new() { Name="Halloween", Start="10-30", End="10-31", Numbers="10, 11" },
        new() { Name="Melbourne Cup", Start="2027-11-02", End="2027-11-02", Numbers="27" },
        new() { Name="Remembrance Day", Start="11-11", End="11-11", Numbers="20" },
    ];
}

public sealed class Rotation
{
    private sealed class Viewer
    {
        public List<string> Recent = new();
        public Dictionary<Guid,DateTimeOffset> Series = new();
        public DateTimeOffset Last;
    }

    private readonly Dictionary<Guid,Viewer> viewers = new();
    private readonly Dictionary<string,int> counts = new();
    private readonly object gate = new();

    private readonly Dictionary<string,long> skips=new();
    public void Skip(string reason) { lock(gate) skips[reason]=skips.GetValueOrDefault(reason)+1; }
    public Dictionary<string,long> Skips() { lock(gate) return new(skips); }

    public Dictionary<string,int> Counts() { lock (gate) return new(counts); }

    public static Clip[] Pool(Clip[] clips, Occasion[] calendar, DateOnly day, IEnumerable<string> metadata)
    {
        var allowed = clips.Where(c=>c.Enabled && c.Weight>0).ToArray();
        var numbers = calendar.Where(o=>o.Includes(day))
            .SelectMany(o=>o.Numbers.Split(',',StringSplitOptions.TrimEntries|StringSplitOptions.RemoveEmptyEntries))
            .Select(n=>n.PadLeft(2,'0')).ToHashSet();
        var holiday = allowed.Where(c=>numbers.Contains(Collection.Number(c.File))).ToArray();
        if (holiday.Length>0) return holiday;
        var tags = metadata.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var themed = allowed.Where(c=>c.Match.Split(',',StringSplitOptions.TrimEntries|StringSplitOptions.RemoveEmptyEntries).Any(tags.Contains)).ToArray();
        return themed.Length>0 ? themed : allowed.Where(c=>c.Everyday).ToArray();
    }

    public Clip? Pick(Clip[] pool, Guid user, Guid? series, DateTimeOffset now, int minutes, int history, int switchSeconds=0)
    {
        if (pool.Length==0) { Skip("Unavailable"); return null; }
        lock (gate)
        {
            if (!viewers.TryGetValue(user,out var viewer)) viewers[user]=viewer=new();
            // Use only eligible requests. A burst should stay quiet until browsing stops.
            var gap=TimeSpan.FromSeconds(Math.Clamp(switchSeconds,0,300));
            bool rapid=gap>TimeSpan.Zero && viewer.Last!=default && now-viewer.Last<gap;
            if (now>viewer.Last) viewer.Last=now;
            if (series is Guid id && id!=Guid.Empty && minutes>0)
            {
                var previousTime=viewer.Series.GetValueOrDefault(id);
                var window=TimeSpan.FromMinutes(Math.Clamp(minutes,0,1440));
                if (viewer.Series.Count>=128 && !viewer.Series.ContainsKey(id))
                    viewer.Series.Remove(viewer.Series.MinBy(kv=>kv.Value).Key);
                // A rapid switch to a new series must not start a long cooldown by itself.
                bool binge=previousTime!=default && now-previousTime<window;
                if ((!rapid || binge) && now>previousTime) viewer.Series[id]=now;
                if (binge) { Skip("Series"); return null; }
            }
            if (rapid) { Skip("Switch"); return null; }
            var candidates=pool.ToList();
            foreach (string previous in viewer.Recent.Take(Math.Clamp(history,0,20)))
            {
                if (candidates.Count==1) break;
                candidates.RemoveAll(c=>c.File==previous);
            }
            int draw=Random.Shared.Next(candidates.Sum(c=>Math.Clamp(c.Weight,1,100)));
            var result=candidates.First(c=>(draw-=Math.Clamp(c.Weight,1,100))<0);
            viewer.Recent.Remove(result.File);
            viewer.Recent.Insert(0,result.File);
            if (viewer.Recent.Count>20) viewer.Recent.RemoveAt(20);
            counts[result.File]=counts.GetValueOrDefault(result.File)+1;
            return result;
        }
    }
}
