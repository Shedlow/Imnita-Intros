"""Package only the plugin assembly for the Jellyfin repository."""
from pathlib import Path
from datetime import datetime, timezone
import hashlib
import json
import zipfile
import xml.etree.ElementTree as ET

version = ET.parse("src/Moonfin.Intros.csproj").findtext(".//Version")
dll = Path("src/bin/Release/net10.0/Moonfin.Intros.dll")
dest = Path("dist") / f"Imnita-Intros-{version}.zip"
dest.parent.mkdir(exist_ok=True)
with zipfile.ZipFile(dest, "w") as z:
    z.writestr(zipfile.ZipInfo(dll.name), dll.read_bytes(), compress_type=zipfile.ZIP_DEFLATED)
manifest = Path("manifest.json")
entry = json.loads(manifest.read_text())[0] if manifest.exists() else {
    "guid": "60ea8eac-69a5-4263-a34e-8108e9c34028",
    "name": "Imnita Intros",
    "description": "Local MP4 cinema prerolls with a seasonal calendar, per-viewer rotation, optional metadata matching and episode cooldowns.",
    "overview": "Control local cinema prerolls on Jellyfin.",
    "owner": "Shedlow",
    "category": "MoviesAndShows",
    "versions": []
}
entry["name"] = "Imnita Intros"
entry["versions"] = [v for v in entry["versions"] if v["version"] != version]
entry["versions"].insert(0, {
    "version": version,
    "targetAbi": "12.4.0.0",
    "changelog": f"See https://github.com/Shedlow/Moonfin-Intros/releases/tag/v{version}",
    "sourceUrl": f"https://github.com/Shedlow/Moonfin-Intros/releases/download/v{version}/{dest.name}",
    "checksum": hashlib.md5(dest.read_bytes()).hexdigest(),
    "timestamp": datetime.now(timezone.utc).strftime("%Y-%m-%dT%H:%M:%SZ")
})
manifest.write_text(json.dumps([entry], indent=2) + "\n")
print(dest)
