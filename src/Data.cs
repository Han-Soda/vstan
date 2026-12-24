using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Globalization;
using System.Text;
using System.Web.Script.Serialization;
using System.Security.Cryptography;
using static Vstan.Lang;

namespace Vstan {
public sealed class Day {
    public int Done,Skipped,Practice;
    public int Level=-1;       // maximum pain during the day
    public int Morning=-1;     // 0 easier, 1 same, 2 worse
    public bool Sharp,Read,Walked,Stopped,Desk,Other;
    public int Walk=-1,Seat=-1;
    public string Note="";
}
// History and settings of the breaks. They live in a separate file, so a damaged one never affects the diary.
public sealed class Past {
    public string Day="",Kind="",Title="",Ids="";
    public bool Done;
    internal string[] Items=>(Ids??"").Split(',');
    internal bool Has(string id)=>Array.IndexOf(Items,id)>=0;
}
public sealed class Tally {
    public int Breaks,Later;               // finished breaks, postponed plan sessions
    public bool Parts;                     // the plan was divided for this day only
    public double Camera,Timer;            // seconds confirmed by the camera and seconds that were only timed
    public List<string> Blocks=new List<string>(),Skipped=new List<string>();
    public Dictionary<string,int> Used=new Dictionary<string,int>();
    public int Asked;                      // reminders to fill in the diary
    internal int Times(string id)=>Used!=null && Used.TryGetValue(id,out int n)?n:0;
}
public sealed class More {
    public List<string> Off=new List<string>(),Extra=new List<string>();
    public List<Past> History=new List<Past>();
    public Dictionary<string,Tally> Days=new Dictionary<string,Tally>();
    public int Plan;                       // 0 one session, 1 parts during the day, 2 only by hand
    public string Feed="off";              // tiktok, instagram, off
    public int FeedVolume=50;
    public bool FeedWaits=true;            // the video pauses when nobody stands in front of the camera
    public string FeedMark="";             // where to continue, a public address of a video
    public List<string> FeedIn=new List<string>();
    public string FeedScreen="",FeedFit="";
    public string Language="en";
    internal Tally Get(DateTime day){
        string k=Store.Key(day);if(!Days.TryGetValue(k,out var t))Days[k]=t=new Tally();return t;
    }
    internal Tally Find(DateTime day)=>Days.TryGetValue(Store.Key(day),out var t)?t:new Tally();

    internal int LastUse(string id)=>History.FindLastIndex(p=>p.Has(id));
    internal void Remember(DateTime day,Session s,bool done){
        History.Add(new Past{Day=Store.Key(day),Kind=s.Kind.ToString(),Title=s.Theme.Length>0?s.Theme:s.Kind.ToString(),Ids=s.Ids,Done=done});
        if(History.Count>60)History.RemoveRange(0,History.Count-60);
    }
    internal void Clean(){
        Off=Off??new List<string>();Extra=Extra??new List<string>();History=History??new List<Past>();
        Days=Days??new Dictionary<string,Tally>();FeedIn=FeedIn??new List<string>();
        Off.RemoveAll(i=>!Library.Has(i) || i=="march");Extra.RemoveAll(i=>!Library.Has(i));History.RemoveAll(p=>p==null);
        foreach(var k in Days.Keys.ToList())if(Days[k]==null)Days.Remove(k);
        foreach(var t in Days.Values){t.Blocks=t.Blocks??new List<string>();t.Skipped=t.Skipped??new List<string>();t.Used=t.Used??new Dictionary<string,int>();}
        if(Feed!="tiktok" && Feed!="instagram")Feed="off";
        if(FeedVolume<0||FeedVolume>100)FeedVolume=50;
        if(Plan<0||Plan>2)Plan=0;
        if(!Lang.All.Any(l=>l.Key==Language))Language="en";
    }
}
public sealed class Store {
    [ScriptIgnore]public More More=new More();
    public string Start="";
    public Dictionary<string,Day> Days=new Dictionary<string,Day>();
    public Calibration Profile;
    public int WorkMinutes=35,BreakMinutes=2;
    public bool Sound=true, Enabled=false;
    public double Elapsed;
    public string Latest="";
    public static string Key(DateTime d)=>d.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);
    public Day Get(DateTime when) {
        string k=Key(when);
        if(!Days.TryGetValue(k,out var val)) Days[k]=val=new Day();
        return val;
    }
    public Day Find(DateTime when)=>Days.TryGetValue(Key(when),out var d)?d:new Day();
    public DateTime Since(){return DateTime.TryParseExact(Start,"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out var day)?day:DateTime.Today;}
    public int Index(DateTime when)=>Math.Max(1,(when.Date-Since()).Days+1);
    public bool Ready()=>Profile!=null && Profile.Valid();
    public void Clean(DateTime day){
        if(Days==null)Days=new Dictionary<string,Day>();
        if(string.IsNullOrEmpty(Start) || Since()>day.Date)Start=Key(day);
        if(WorkMinutes<20 || WorkMinutes>60) WorkMinutes=35;
        if(BreakMinutes<2 || BreakMinutes>3) BreakMinutes=2;
        if(!Ready())Enabled=false;
        if(Latest!=Key(day)) Elapsed=0;
        Elapsed=Math.Min(Math.Max(0,Elapsed),WorkMinutes*60);
    }
    public int GoodSessions(DateTime today){
        int good=0;
        for(var t=Since();t<today;t=t.AddDays(1)){
            var prev=Find(t);var next=Find(t.AddDays(1));
            if(prev.Stopped || next.Morning==2 || next.Sharp || next.Level>=4)good=0;
            else if(prev.Practice>0 && next.Morning>=0 && next.Morning<2)good++;
        }
        return good;
    }
    public int Load(DateTime t){
        var d=Find(t);var prev=Find(t.AddDays(-1));
        if(d.Morning<0 || d.Level<0 || d.Morning==2 || d.Level>=4 || d.Sharp || d.Stopped || d.Other)return -1;
        if(prev.Morning==2 || prev.Stopped || prev.Sharp || prev.Level>=4)return 0;
        int n=Index(t);
        if(n<8 || GoodSessions(t)<2)return 1;
        if(n<15 || GoodSessions(t)<4)return 2;
        int good=GoodSessions(t);
        return n<22 || good<6 ? 3 : Math.Min(8,4+(good-6)/2);
    }
}
internal sealed class Vault {
    internal readonly string Root;
    readonly string file,extra;
    internal bool Failed;
    internal string Warning="";            // translated when it is shown
    bool restored;
    public Vault(string dir=null){
        Root=dir??Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"VstanApp");
        file=Path.Combine(Root,"state.dat");extra=Path.Combine(Root,"breaks.dat");
    }
    static T Open<T>(string path)=>new JavaScriptSerializer().Deserialize<T>(
        Encoding.UTF8.GetString(ProtectedData.Unprotect(File.ReadAllBytes(path),null,DataProtectionScope.CurrentUser)));
    static byte[] Pack(object o)=>ProtectedData.Protect(Encoding.UTF8.GetBytes(new JavaScriptSerializer().Serialize(o)),null,DataProtectionScope.CurrentUser);
    // Settings of the breaks are not critical. A damaged file is replaced, the diary is not affected.
    More ReadMore(){
        foreach(var f in new[]{extra,extra+".bak"})try{if(File.Exists(f)){var m=Open<More>(f);if(m!=null)return m;}}catch{}
        return new More();
    }
    void SaveMore(More m){
        string tmp=extra+".tmp";File.WriteAllBytes(tmp,Pack(m));
        if(File.Exists(extra))File.Replace(tmp,extra,extra+".bak");else File.Move(tmp,extra);
    }
    public Store Read(DateTime today){
        Store state=null;
        foreach(var f in new[]{file,file+".bak"}){
            if(!File.Exists(f))continue;
            try{
                var raw=ProtectedData.Unprotect(File.ReadAllBytes(f),null,DataProtectionScope.CurrentUser);
                state=new JavaScriptSerializer().Deserialize<Store>(Encoding.UTF8.GetString(raw));
                if(state!=null){if(f!=file){restored=true;Warning=Mark("The data was restored from the backup copy.");}break;}
            }catch{Warning=Mark("The data could not be read. The original file is kept.");}
        }
        if(state==null && File.Exists(file))Failed=true;
        state=state??new Store();
        state.More=ReadMore();state.More.Clean();
        state.Clean(today);return state;
    }
    public bool Save(Store state){
        try {
            Directory.CreateDirectory(Root);
            var plain=Encoding.UTF8.GetBytes(new JavaScriptSerializer().Serialize(state));
            var buffer=ProtectedData.Protect(plain,null,DataProtectionScope.CurrentUser);
            string tmp=file+".tmp";
            File.WriteAllBytes(tmp,buffer);
            if(Failed && File.Exists(file)) File.Move(file,file+"."+DateTime.Now.Ticks+".old");
            if(File.Exists(file))File.Replace(tmp,file,restored?null:file+".bak");
            else File.Move(tmp,file);
            Failed=restored=false;             // the main file is good again, the next save refreshes the backup
            try{SaveMore(state.More);return true;}catch{}
        }catch {Failed=true;}
        Warning=Mark("The data could not be saved. Check the free disk space.");return false;
    }
}

internal static class Plan {
    public static readonly int[] Days={3,5,7,10,12,14,17,19,21,24,26,28};
    public static bool Active(int n)=> n>30?(n-31)%7==0||(n-31)%7==2||(n-31)%7==4:Days.Contains(n);
    public static bool Review(int n)=>n==1||n==7||n==14||n==21||n==30;
    public static string Phase(int n)=>n<=2?Tr("Easy start"):n<=7?Tr("Back into rhythm"):n<=14?Tr("A little more"):n<=21?Tr("Bending again"):n<=30?Tr("Make it stick"):Tr("Keep the habit");
    public static string Summary(int n)=>n<=2?Tr("Everyday things and comfortable walking. Leave heavy bags and twisting for later."):
      n<=7?Tr("Do one session at a time, with a day of rest in between. A sharp pain in the lower back is a reason to stop."):
      n<=14?Tr("After two comfortable sessions, add one rep per side or five minutes of walking. Change only one thing at a time."):
      n<=21?Tr("When you feel better, bring back simple bending. Add a light weight separately from any increase in training."):
      n<=30?Tr("Gradually make your walk longer, or add one more sit-to-stand. Don’t test your back with a heavy load."):
      Tr("Keep three sessions a week and ordinary walking. If the pain keeps coming back, plan a visit to a doctor.");
    public static string Detail(int n){
        if(n<3)return Tr("If your back aches, try walking for 5–10 minutes several times a day. If the walk feels easy, don’t cut it short because of the timer. A warm shower can help you relax.");
        if(n<=7)return Tr("A session takes about 6 minutes. Start with 2 minutes of walking. On each side, do 3 bird dogs and 2 side planks from the knees. Then stand up from a chair 5 times. Stop if you feel a sharp pain.");
        if(n<=14)return Tr("An example of an increase: 4 bird dogs instead of 3. Hold for 5 seconds. If you did not note how you feel in the mornings, or if it got worse, stay at the same level or rest.");
        if(n<=21)return Tr("Start with 3 shallow bends towards a table without any weight. Move your hips back and bend your knees a little. If it is easy, on another day carry a litre of water for 30 seconds. Turn by moving your feet, not by twisting. Increase either the time or the weight.");
        return Tr("If it goes well, work up to 8–10 smooth sit-to-stands. Three sessions a week is enough. Build up slowly. Leave out strength exercises on a day of heavy physical work.");
    }
    public static string Prompt(Day d){
        if(d.Sharp || d.Other)return Tr("No strength work today. Check the warning signs in the guide.");
        if(d.Morning==2 || d.Level>=4 || d.Stopped)return Tr("Take it easier today. Move only as far as feels comfortable.");
        if(d.Morning<0 || d.Level<0)return Tr("Note your pain and how you felt on waking.");
        return Tr("Go by how you feel. Stop if the pain is sharp.");
    }
}
internal sealed class WorkClock {
    public double Time;
    public double Limit;
    public WorkClock(double elapsed,int minutes){Time=elapsed;Limit=minutes*60;}
    public bool Tick(double dt,bool active){
        if(active && dt>0 && dt<=3.0) Time=Math.Min(Limit,Time+dt);
        return active && Time>=Limit;
    }
    public void Next(){Time=0;}
}

}

