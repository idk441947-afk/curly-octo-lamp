using System;
using System.IO;
using System.Text.Json;
using Mines;
class Economy
{
    static void Check(bool ok) { if(!ok) throw new Exception("Economy check failed"); }
    static void Main()
    {
        var p = new Profile();
        Check(p.Valid() && p.level == 1 && p.money == 0 && p.picks[0]);
        Check(!p.BuyPick(1));
        for(int i=0;i<10;i++) Check(p.Add(i));
        Check(!p.Add(10));
        Check(p.SellAll()==6982 && p.Count==0);
        Check(!p.BuyPick(1));
        p.Gain(100);
        Check(p.level==3 && p.BuyPick(1) && p.money==6882);
        Check(p.BuyLamp() && p.lightOn && p.BuyBag() && p.Capacity==20);
        Check(p.MarkSecret(11) && !p.MarkSecret(11));
        Check(p.Work(mined:3)>0 && p.Work(sold:999)>0);
        var free=Profile.Sandbox(p);
        Check(free.picks[7] && !p.picks[7]);
        p.Gain(int.MaxValue);
        Check(p.level==100 && p.xp==0 && p.CanEnter(50));
        p.pending[3]=1;
        string folder=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString());
        var json=new JsonSerializerOptions{IncludeFields=true,IgnoreReadOnlyProperties=true};
        var j=new Journal(folder);
        j.Save(p, a=>JsonSerializer.Serialize(a,json));
        p.Credit(1);
        j.Save(p, a=>JsonSerializer.Serialize(a,json));
        File.WriteAllText(Path.Combine(folder,"lift-1.sav"),"truncated");
        var q=j.Load(s=>JsonSerializer.Deserialize<Profile>(s,json));
        Check(j.Recovered && q.level==100 && q.money==p.money-1 && q.pending[3]==1 && q.Discovered(11));
        Directory.Delete(folder,true);
        Console.WriteLine("Economy, XP, purchases, sandbox isolation and damaged save recovery passed.");
    }
}
