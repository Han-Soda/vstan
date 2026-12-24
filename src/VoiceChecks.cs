#if QA
using System;
using System.Collections.Generic;
using System.Linq;
using static Vstan.Lang;
namespace Vstan {
internal sealed partial class Shell {
    // Phrases are rendered into memory, nothing is played.
    static readonly Dictionary<string,double> spoken=new Dictionary<string,double>();
    static dynamic mute;static string muteFor;
    const double Delay=.17;                // from the call to the first sound, measured in real time
    static double Length(string text){
        if(muteFor!=Code){muteFor=Code;mute=Speaker();spoken.Clear();}
        if(spoken.TryGetValue(text,out double known))return known;
        if(mute==null)return -1;
        dynamic s=Activator.CreateInstance(Type.GetTypeFromProgID("SAPI.SpMemoryStream"));
        s.Format.Type=22;mute.AudioOutputStream=s;mute.Speak(text,0);
        byte[] d=(byte[])s.GetData();int last=0;
        for(int i=0;i+1<d.Length;i+=2)if(Math.Abs((short)(d[i]|d[i+1]<<8))>260)last=i;
        return spoken[text]=last/2/22050d;
    }
    static void CheckVoice(){
        if(Length("Check.")<=0){Console.WriteLine("SKIP Windows has no voice for "+Code);return;}
        var bad=new List<string>();int phrases=0;double tight=9;
        void Look(string name,List<Stage> stages){
            var line=new List<Tuple<double,Cue>>();double t=0;
            foreach(var s in stages){foreach(var v in s.Voice)line.Add(Tuple.Create(t+v.At,v));t+=s.Seconds;}
            for(int i=0;i<line.Count;i++){
                if(line[i].Item2.Count)continue;
                double len=Length(line[i].Item2.Text)+Delay,end=line[i].Item1+len;phrases++;
                var next=line.Skip(i+1).FirstOrDefault(v=>!v.Item2.Count);
                double room=(next?.Item1??t)-end;tight=Math.Min(tight,room);
                if(room<.05)bad.Add($"{name}: «{line[i].Item2.Text}» {len:F1} s, next phrase after {(next?.Item1??t)-line[i].Item1:F1} s");
                // Counting starts a second after the command.
                var count=line.Skip(i+1).FirstOrDefault();
                if(count!=null && count.Item2.Count && count.Item1-end<-.02)bad.Add($"{name}: «{line[i].Item2.Text}» covers the count by {end-count.Item1:F2} s");
            }
            // The last number ends before the next command.
            foreach(var c in line.Where(v=>v.Item2.Count))if(Length(c.Item2.Text)+Delay>.8)bad.Add("Slow count "+c.Item2.Text);
        }
        for(int load=0;load<=8;load++)foreach(var id in new[]{"dog","side","seat","bridge","curl"})foreach(bool first in new[]{true,false})
            Look(id+" load "+load+(first?" first":""),Doses.Make(id,load,first).Stages);
        Look("cat",Doses.Cat().Stages);
        foreach(var e in Library.All.Where(e=>!e.Timer))Look(e.Id,Block.Standing(e,e.Seconds).Stages);
        Look("walk",Planner.Walking().Blocks[0].Stages);
        var day=new DateTime(2026,3,2);
        for(int i=0;i<60;i++){
            var s=Healthy(i%2==0?12:26,day);s.More.Get(day).Breaks=1;if(i%5==0)s.More.Off.Add("dog");if(i%7==0){s.More.Off.Add("dog");s.More.Off.Add("side");}
            var c=Planner.Circle(s,day,new Random(i),i%3==0);Look("circle "+i,c.Blocks.TakeWhile(b=>b.Camera).SelectMany(b=>b.Stages).ToList());
            var w=Planner.Warmup(s,day,new Random(i),day);Look("warm-up "+w.Title,w.Blocks.SelectMany(b=>b.Stages).ToList());
        }
        foreach(var b in bad.Distinct().Take(40))Console.WriteLine("  ! "+b);
        // On the floor the voice must be sufficient: no silent stage and no long silence.
        double quiet=0;string at="";
        foreach(var id in new[]{"dog","side","seat","bridge","curl","cat"}){
            double t=0,last=0;foreach(var s in Doses.Make(id,2).Stages){
                if(s.Voice.Count==0)throw new Exception("Silent stage "+id+" "+s.Title);
                foreach(var v in s.Voice){double gap=t+v.At-last;if(gap>quiet){quiet=gap;at=id+" "+s.Title;}last=t+v.At+Length(v.Text);}
                t+=s.Seconds;
            }
        }
        Yes(bad.Count==0,$"{phrases} phrases fit their time, the tightest margin is {tight:F2} s, the longest silence on the floor is {quiet:F1} s ({at})");
    }
}
}
#endif
