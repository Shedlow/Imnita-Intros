using System.Security.Cryptography;
using System.Text.Json;

namespace Imnita.Intros;

// A single, reversible migration for the original public package. Jellyfin
// remains responsible for normal upgrades and all other plugin directories.
internal static class LegacyMigration
{
    internal static bool IsPlugin(string? name) => name is "Imnita.Intros" or "Moonfin.Intros";

    // Import once, retaining the old XML for rollback. Publish only a complete copy.
    internal static void ImportSettings(string directory)
    {
        var source=Path.Combine(directory,"Moonfin.Intros.xml");
        var dest=Path.Combine(directory,"Imnita.Intros.xml");
        if (Path.Exists(dest) || !File.Exists(source)) return;
        if (new FileInfo(source).LinkTarget!=null) throw new IOException("Refusing linked legacy settings.");
        var temporary=dest+"."+Guid.NewGuid().ToString("N")+".tmp";
        try
        {
            File.Copy(source,temporary);
            using (var reader=System.Xml.XmlReader.Create(temporary))
            {
                if (!reader.IsStartElement("Settings")) throw new InvalidDataException("Unexpected legacy settings root.");
                while (reader.Read()) { }
            }
            File.Move(temporary,dest);
        }
        finally { File.Delete(temporary); }
    }

    internal const string Legacy = "Moonfin Intros_1.0.0.0";

    private const string Hash = "5D2335F1382E206DAC0AEFAA4D39D7781BDEC8D8683D27B48ADDEC241CD4A64A";
    internal static string? Run(string plugins, Guid id, bool stopping)
    {
        var messages=new List<string>();
        foreach (var (folder,version,hash) in new[] {
            (Legacy,"1.0.0.0",Hash),
            ("Imnita Intros_1.1.0.0","1.1.0.0","82928AC6BAC58A68FF08EF1A4F4C70D5A1F2E6BC4E0355D803BA8272E190D677"),
            ("Imnita Intros_1.2.0.0","1.2.0.0","52B0C1F50DAD6373AF25E37725794B4292A372343E86A3D5CF95A44D373F911F"),
            ("Imnita Intros_1.2.1.0","1.2.1.0","A345A371FECAD24EDBCFDF9456713FA87EB67F7BBAC2BD6A36F86069CADE8F5E")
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
        var review = "Review legacy version "+version+" in the plugins directory. Automatic backup skipped.";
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
        if (!stopping) return "Restart Jellyfin once to back up and retire legacy version "+version+" during shutdown.";
        Directory.Move(old.FullName, dest);
        return "Legacy version "+version+" moved to "+backup+" beside the plugins folder.";
    }
}
