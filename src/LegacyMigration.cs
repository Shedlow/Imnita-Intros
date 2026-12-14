using System.Security.Cryptography;
using System.Text.Json;

namespace Moonfin.Intros;

// A single, reversible migration for the original public package. Jellyfin
// remains responsible for normal upgrades and all other plugin directories.
internal static class LegacyMigration
{
    internal const string Legacy = "Moonfin Intros_1.0.0.0";

    private const string Hash = "5D2335F1382E206DAC0AEFAA4D39D7781BDEC8D8683D27B48ADDEC241CD4A64A";
    internal static string? Run(string plugins, Guid id, bool stopping)
    {
        var messages=new List<string>();
        foreach (var (folder,version,hash) in new[] {
            (Legacy,"1.0.0.0",Hash),
            ("Imnita Intros_1.1.0.0","1.1.0.0","82928AC6BAC58A68FF08EF1A4F4C70D5A1F2E6BC4E0355D803BA8272E190D677"),
            ("Imnita Intros_1.2.0.0","1.2.0.0","52B0C1F50DAD6373AF25E37725794B4292A372343E86A3D5CF95A44D373F911F")
        })
        {
            var result=Check(plugins,id,stopping,folder,version,hash);
            if (result!=null) messages.Add(result);
        }
        return messages.Count==0 ? null : string.Join(" ",messages);
    }

    private static string? Check(string plugins, Guid id, bool stopping, string folder, string version, string hash)
    {
        var backup="Imnita-Intros-backup-"+version;
        var root = new DirectoryInfo(plugins);
        var old = new DirectoryInfo(Path.Combine(root.FullName, folder));
        if (!old.Exists) return null;
        var review = "Review "+folder+" in the plugins directory. Automatic backup skipped.";
        if (root.Parent == null || root.LinkTarget != null || old.LinkTarget != null) return review;
        var files = old.GetFileSystemInfos();
        if (files.Length != 2 || files.Any(f => f is not FileInfo || f.LinkTarget != null ||
            f.Name is not ("Moonfin.Intros.dll" or "meta.json"))) return review;
        var meta = new FileInfo(Path.Combine(old.FullName, "meta.json"));
        if (meta.Length > 65536) return review;
        using var doc = JsonDocument.Parse(File.ReadAllBytes(meta.FullName));
        var data = doc.RootElement;
        if (data.GetProperty("guid").GetGuid() != id ||
            data.GetProperty("name").GetString() is not ("Moonfin Intros" or "Imnita Intros") ||
            data.GetProperty("version").GetString() != version) return review;
        using (var dll = File.OpenRead(Path.Combine(old.FullName, "Moonfin.Intros.dll")))
            if (Convert.ToHexString(SHA256.HashData(dll)) != hash) return review;

        // Move only. Never replace an existing backup or delete files.
        var dest = Path.Combine(root.Parent.FullName, backup);
        if (Path.Exists(dest)) return review;
        if (!stopping) return "Restart Jellyfin once to back up and retire "+folder+" during shutdown.";
        Directory.Move(old.FullName, dest);
        return folder+" moved to "+backup+" beside the plugins folder.";
    }
}
