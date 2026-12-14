using Moonfin.Intros;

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
