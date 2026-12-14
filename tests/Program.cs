using Imnita.Intros;

static void Check(bool value, string name)
{
    if (!value) throw new Exception(name);
    Console.WriteLine($"PASS {name}");
}
var clips=Enumerable.Range(1,50).Select(i=>Collection.New($"{i:00}-sample.mp4",Guid.NewGuid())).ToArray();
var cal=Collection.Calendar();
Clip[] Pool(int m,int d,params string[] match)=>Rotation.Pool(clips,cal,new DateOnly(2027,m,d),match);
Check(Pool(5,1).Length==30,"Default pool");
Check(Pool(1,4).Length==2 && Pool(12,29).Length==2 && Pool(1,5).Length==30,"Cross-year dates");
Check(Pool(12,28,"Anime").Length==4,"Season takes priority through the final day");
Check(Pool(5,1,"anime").Length==3 && Pool(5,1,"F1").Length==2,"Metadata");
Check(Pool(10,31).Length==2,"Halloween");
var r=new Rotation();
var uid=Guid.NewGuid();
var tv=Guid.NewGuid();
var now=DateTimeOffset.UtcNow;
Clip? Next(Guid user, int m=0)=>r.Pick(clips,user,tv,now.AddMinutes(m),60,5);
Check(Next(uid)!=null && Next(uid,30)==null && Next(uid,80)==null && Next(uid,141)!=null,"Rolling cooldown");
Check(Next(Guid.NewGuid())!=null,"Viewer isolation");
var seq=Enumerable.Range(0,5).Select(i=>r.Pick(Pool(12,15),uid,null,now,0,5)!.File).ToList();
Check(seq.Take(4).Distinct().Count()==4 && seq[4]==seq[0],"Small pool recency");
Check(r.Pick([],uid,null,now,0,0)==null,"Empty folder");

var root=Directory.CreateTempSubdirectory();
try
{
    var original=Path.Combine(root.FullName,"Moonfin.Intros.xml");
    var current=Path.Combine(root.FullName,"Imnita.Intros.xml");
    File.WriteAllText(original,"<Settings><History>9</History></Settings>");
    LegacyMigration.ImportSettings(root.FullName);
    Check(File.ReadAllText(current)==File.ReadAllText(original),"Import legacy XML and retain rollback copy");
    File.WriteAllText(current,"<Settings><History>8</History></Settings>");
    LegacyMigration.ImportSettings(root.FullName);
    Check(File.ReadAllText(current).Contains(">8<"),"Never overwrite current settings");
    Check(LegacyMigration.IsPlugin("Imnita.Intros") && LegacyMigration.IsPlugin("Moonfin.Intros") && !LegacyMigration.IsPlugin("Moonfin.Server"),"Recognize both plugin assemblies");
    var plugins=Path.Combine(root.FullName,"plugins");
    var id=Guid.NewGuid();
    string? Run()=>LegacyMigration.Run(plugins,id,true);
    Directory.CreateDirectory(plugins);
    Check(Run()==null,"Clean install");
    var old=Directory.CreateDirectory(Path.Combine(plugins,LegacyMigration.Legacy)).FullName;
    var dll=Path.Combine(old,"Moonfin.Intros.dll");
    var meta=Path.Combine(old,"meta.json");
    File.WriteAllText(dll,"custom");
    File.WriteAllText(meta,System.Text.Json.JsonSerializer.Serialize(new {guid=id,name="Moonfin Intros",version="1.0.0.0"}));
    Check(Run()!=null && File.Exists(dll),"Keep unofficial binaries");
    File.WriteAllText(Path.Combine(old,"other.txt"),"leave alone");
    Check(Run()!=null && Directory.Exists(old),"Keep mixed directories");
}
finally { root.Delete(true); }
Check(!Playback.Allow("fresh",1,false) && Playback.Allow("fresh",0,true),"Skip saved progress, allow replay");
Check(!Playback.Allow("new",0,true) && Playback.Allow("new",0,false),"Unwatched only");
Check(Playback.Allow("always",100,true) && !Playback.Allow("off",0,false),"Always and off");
Check(Playback.Resolve("off","fresh",false,["anime"])=="fresh","Separate anime library");
Check(Playback.Resolve("off","",false,["anime"])=="off","Anime inherits disabled TV");
Check(Playback.Resolve("always","always",true,["off","anime"])=="off","Disabled library takes priority");
Check(Playback.Matches("Anime, manga",["MANGA"]) && !Playback.Matches("Anime",["Animation"]),"Exact metadata");
Check(Playback.Resolve("fresh","off",true,["always"])=="always","Explicit library above genre");
var rapid=new Rotation();
Parallel.For(0,200,i=>CheckPick(rapid.Pick(clips,uid,null,now,0,5)));
static void CheckPick(Clip? c){if(c==null)throw new Exception("Concurrent pick failed");}
Check(rapid.Counts().Values.Sum()==200,"200 concurrent picks");
var binge=new Rotation();
var other=Guid.NewGuid();
Clip? Watch(int seconds,Guid? series=null)=>binge.Pick(clips,uid,series,now.AddSeconds(seconds),90,5,20);
Check(Watch(0,tv)!=null && Watch(1,other)==null && Watch(19)==null && Watch(38)==null,"Rapid switching extends quiet period");
Check(Watch(58,other)!=null && Watch(100,tv)==null && Watch(5000,other)==null,"Independent series windows and new series after browsing");
Check(Watch(5500,tv)!=null,"Series cooldown expires at boundary");
Check(binge.Skips()["Series"]==2 && binge.Skips()["Switch"]==3,"Skip counters");
var burst=new Rotation();
Parallel.For(0,100,i=>burst.Pick(clips,uid,null,now,90,5,20));
Check(burst.Counts().Values.Sum()==1 && burst.Skips()["Switch"]==99,"Concurrent switch suppression");
Check(burst.Pick(clips,other,null,now,90,5,20)!=null,"Separate viewers while switching");
