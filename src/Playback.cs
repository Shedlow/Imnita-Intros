namespace Imnita.Intros;

public sealed class LibraryRule
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Mode { get; set; } = "";
}

public static class Playback
{
    public static bool Matches(string names, IEnumerable<string> metadata)
    {
        var terms=names.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        return terms.Length>0 && metadata.Intersect(terms,StringComparer.OrdinalIgnoreCase).Any();
    }

    public static string Resolve(string standard, string anime, bool matchesAnime, IEnumerable<string> libraries)
    {
        var modes=libraries.ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (modes.Contains("off")) return "off";
        foreach (var mode in new[]{"new","fresh","always"})
            if (modes.Contains(mode)) return mode;
        return (matchesAnime || modes.Contains("anime")) && anime.Length>0 ? anime : standard;
    }

    public static bool Allow(string mode,long position,bool played) => mode switch
    {
        "always" => true,
        "fresh" => position<=0,
        "new" => position<=0 && !played,
        _ => false
    };
}
