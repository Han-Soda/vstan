#if QA
using System;
using System.Collections.Generic;
using System.Linq;
namespace Vstan {
internal sealed partial class Shell {
    static Store Healthy(int dayNumber,DateTime today){
        var s=new Store{Start=Store.Key(today.AddDays(1-dayNumber)),Profile=new Calibration{DeviceId="x",StandY=.24,StandHip=.69,SitY=.72,StandWidth=.25,SitWidth=.5,Aspect=1.77},Enabled=true};
        for(int i=1;i<=dayNumber;i++){
            var d=s.Get(s.Since().AddDays(i-1));d.Level=1;d.Morning=1;
            if(i<dayNumber && Plan.Active(i))d.Practice=1;
        }
        return s;
    }
    // Finishes a session the way a person would, without a camera or windows.
    static void Perform(Store s,DateTime day,Session x,Action<Block> each=null){
        var t=s.More.Get(day);var d=s.Get(day);
        var f=new Flow(x){Closed=b=>{
            if(b.Skipped)return;
            t.Used[b.Ex.Id]=t.Times(b.Ex.Id)+1;if(!b.Camera)t.Timer+=b.Counted;
            if(x.Kind==Kind.Plan && !b.Camera && b.Ex.Timer){t.Blocks.Add(Planner.SlotOf(b.Ex.Id));if(d.Practice==0&&Planner.Remaining(s,day).Count==0)d.Practice++;}
            each?.Invoke(b);
        }};
        double now=0;int guard=0;
        while(!f.Finished && guard++<100000){now+=.2;if(f.Camera)f.Confirm(now,"");else f.Tick(.2);}
        if(!f.Finished)throw new Exception("Session never ends "+x.Title);
        if(Math.Abs(f.CameraSeconds-x.CameraSeconds)>.001 || Math.Abs(f.TimerSeconds-x.TimerSeconds)>.05)
            throw new Exception($"Wrong clocks {x.Title}: camera {f.CameraSeconds} of {x.CameraSeconds}, timer {f.TimerSeconds} of {x.TimerSeconds}");
        t.Breaks++;t.Camera+=f.CameraSeconds;s.More.Remember(day,x,true);
    }
    static void CheckPlanner(){
        var start=new DateTime(2026,3,2);var r=new Random(7);
        int softRepeats=0,softTheme=0;
        int breaks=0,circles=0,repeats=0,sameTheme=0,sameGroup=0,gentle=0,unknown=0,floor=0;var themes=new HashSet<string>();var used=new Dictionary<string,int>();
        foreach(int minutes in new[]{2,3})foreach(int mode in new[]{0,1}){
            var s=Healthy(1,start);s.BreakMinutes=minutes;s.More.Plan=mode;s.More.Off.Add("rock");
            DateTime? lastCircle=null;
            for(int n=0;n<120;n++){
                var day=start.AddDays(n);var d=s.Get(day);d.Level=d.Morning=-1;
                int state=r.Next(14);
                var seen=new List<Session>();int whole=0;var parts=new List<string>();
                for(int b=0;b<13;b++){
                    if(b==1 && state!=0){d.Morning=state==1?2:r.Next(2);d.Level=state==2?5:state==3?3:r.Next(3);if(state==4)d.Other=true;}
                    if(b==7 && state==5)d.Stopped=true;
                    var tone=Planner.ToneOf(s,day);bool permitted=Planner.Permitted(s,day);
                    int before=s.More.History.Count;
                    var x=Planner.Next(s,day,r,day.AddHours(9+b*.7));
                    if(x.Kind==Kind.Plan){
                        if(!permitted || b==0 || d.Morning<0 || d.Level<0)throw new Exception("Plan offered against the rules");
                        if(lastCircle!=null && (day-lastCircle.Value).Days==1)throw new Exception("No rest day before the plan");
                        foreach(var k in x.Blocks.Where(q=>!q.Camera))parts.Add(k.Ex.Id);
                        if(mode==0)whole++;else if(x.Blocks.Count(q=>!q.Camera)!=1)throw new Exception("A part has one exercise");
                        if(!x.Blocks[0].Camera || x.Blocks[0].Seconds<40)throw new Exception("No confirmed warm-up");
                        if(x.Blocks.Count(q=>!q.Camera)==3 && (x.Seconds<300||x.Seconds>475))throw new Exception("Circle length "+x.Seconds);
                    }else{
                        double sum=x.CameraSeconds+x.TimerSeconds;
                        if(Math.Abs(sum-minutes*60)>.01)throw new Exception($"Break length {sum} {x.Title}");
                        foreach(var q in x.Blocks){
                            if(q.Ex.Plan||q.Ex.Extra||q.Ex.Id=="rock")throw new Exception("Forbidden exercise "+q.Ex.Id);
                            if(tone==Tone.Gentle && (q.Ex.Load>0||q.Ex.Timer||q.Ex.Id=="stride"))throw new Exception("Too hard for a bad day: "+q.Ex.Id);
                            if(tone!=Tone.Fine && (q.Ex.Load>1||q.Ex.Timer))throw new Exception("Raised load without the diary: "+q.Ex.Id);
                            if(q.Ex.Id=="hinge" && (s.Load(day)<3||s.Index(day)<15))throw new Exception("Bending too early");
                            if(q.Seconds<14.9)throw new Exception("Too short "+q.Ex.Id+" "+q.Seconds);
                        }
                        if(!x.Blocks[0].Camera||!x.Blocks.Last().Camera)throw new Exception("A break starts and ends with confirmed standing");
                        if(x.Blocks.Sum(q=>q.Ex.Load>0?q.Counted:0)>minutes*60*.62)throw new Exception("Too much work in one break");
                        if(tone==Tone.Gentle)gentle++;if(d.Morning<0)unknown++;if(x.HasTimer)floor++;
                        // Repeats among the previous breaks.
                        var h=s.More.History;
                        for(int k=1;k<=12&&k<=h.Count;k++)if(h[h.Count-k].Ids==x.Ids){if(tone==Tone.Gentle)softRepeats++;else repeats++;break;}
                        if(h.Count>0 && h[h.Count-1].Title==x.Title){if(tone==Tone.Gentle)softTheme++;else sameTheme++;}
                        if(h.Count>0){
                            var z=h[h.Count-1].Items.Select(Library.Get).Where(e=>e.Load>0).Select(e=>e.Zone);
                            if(x.Blocks.Any(q=>q.Ex.Load>0 && z.Contains(q.Ex.Zone)))sameGroup++;
                        }
                    }
                    themes.Add(x.Title);foreach(var q in x.Blocks)used[q.Ex.Id]=used.TryGetValue(q.Ex.Id,out int c)?c+1:1;
                    Perform(s,day,x);breaks++;seen.Add(x);
                }
                var t=s.More.Get(day);
                foreach(var k in new[]{("heels",4),("hipside",4),("hipback",4),("balance",4),("hipopen",4),("pelvic",4),("hinge",1),("cat",1)})
                    if(t.Times(k.Item1)>k.Item2)throw new Exception("Daily limit "+k.Item1);
                if(t.Times("hipside")+t.Times("hipback")+t.Times("balance")>6)throw new Exception("Daily limit of the hips");
                if(whole>1 || parts.Count!=parts.Distinct().Count() || parts.Count>3)throw new Exception("The daily norm was repeated");
                if(parts.Count>0){lastCircle=day;circles++;if(d.Practice!=(parts.Count==3?1:0))throw new Exception("Practice is counted wrongly");}
                if(mode==1)for(int k=1;k<seen.Count;k++)if(seen[k].Kind==Kind.Plan&&seen[k-1].Kind==Kind.Plan)throw new Exception("Parts without a pause");
            }
        }
        Console.WriteLine($"  {breaks} breaks, themes {themes.Count}, repeats within 12 breaks {repeats} (gentle days {softRepeats} of {gentle}), same title in a row {sameTheme} (gentle {softTheme}), same muscle group in a row {sameGroup}");
        Console.WriteLine("  used: "+string.Join(" ",used.OrderByDescending(v=>v.Value).Select(v=>v.Key+" "+v.Value)));
        Yes(repeats==0 && sameTheme<=breaks*.01 && softRepeats<=gentle*.02,"Every break differs from the previous twelve");
        Yes(sameGroup<breaks*.24,"The same muscles rarely work in two breaks in a row");
        Yes(circles>60 && gentle>300 && unknown>100 && floor>60,$"Plan on {circles} days, gentle breaks {gentle}, breaks without the diary {unknown}, breaks with a floor exercise {floor}");
        Yes(Library.All.Where(e=>!e.Extra&&e.Id!="rock").All(e=>used.ContainsKey(e.Id)),"Every available exercise appears");

        // Repetitions and holds for every load, written out once more to catch an accidental change.
        for(int load=0;load<=8;load++){
            int dog=load==0?2:load==1?3:4,side=load==0?1:load<=2?2:3,seat=load==0?3:load<4?5:Math.Min(10,load+2);
            var a=Doses.Make("dog",load);var b=Doses.Make("side",load);var c=Doses.Make("seat",load);
            if(a.Stages.Count(x=>x.To==1)!=dog*2 || b.Stages.Count(x=>x.To==1)!=side*2 || c.Stages.Count(x=>x.To==1)!=seat)throw new Exception("Dose "+load);
            if(a.Stages.Where(x=>x.To==1).Any(x=>x.Seconds!=5) || b.Stages.Where(x=>x.To==1).Any(x=>x.Seconds!=(load==0?3:5)))throw new Exception("Hold "+load);
        }
        Yes(true,"Repetitions and holds match the 30-day plan at every load");
        int count=0;
        foreach(int n in Plan.Days){var s=Healthy(n,start);var x=Planner.Circle(s,start,r);
            if(x.Blocks.Count(q=>!q.Camera)!=3)throw new Exception("Day "+n);count++;}
        Yes(count==12 && Healthy(30,start).Load(start)>=6,"Twelve training days with a gentle progression");

        var one=Healthy(12,start);
        Yes(!Planner.Ready(one,start),"The first break of the day is ordinary");
        one.More.Get(start).Breaks=1;Yes(Planner.Ready(one,start),"The plan comes later");
        one.Get(start).Morning=-1;Yes(!Planner.Ready(one,start) && Planner.ToneOf(one,start)==Tone.Careful,"No plan without the diary");
        one.Get(start).Morning=2;Yes(!Planner.Ready(one,start) && Planner.ToneOf(one,start)==Tone.Gentle,"No plan after a bad morning");
        one.Get(start).Morning=1;one.Get(start.AddDays(-1)).Practice=1;Yes(!Planner.Ready(one,start),"No plan on two days in a row");
        one.Get(start.AddDays(-1)).Practice=0;one.More.Get(start.AddDays(-1)).Blocks.Add("dog");Yes(!Planner.Ready(one,start),"A part of yesterday's circle also needs rest");
        one.More.Get(start.AddDays(-1)).Blocks.Clear();
        one.More.Get(start).Blocks.Add("dog");var rest=Planner.Next(one,start,r);
        Yes(rest.Kind==Kind.Plan && rest.Part && rest.Blocks.Where(b=>!b.Camera).Select(b=>b.Ex.Id).SequenceEqual(new[]{"side"}),"An interrupted circle continues with the next exercise only");
        one.More.Get(start).Skipped.Add("side");Yes(Planner.Remaining(one,start).SequenceEqual(new[]{"seat"}),"A refused exercise is not offered again today");
        one.More.Get(start).Later=3;Yes(!Planner.Ready(one,start),"Three postponements end the offers for today");
        var after=Healthy(12,start);after.Get(start).Morning=after.Get(start).Level=-1;after.Get(start.AddDays(-1)).Stopped=true;
        Yes(Planner.ToneOf(after,start)==Tone.Gentle,"The morning after a flare-up is gentle until the diary is filled in");
        after.Get(start).Morning=1;after.Get(start).Level=1;Yes(Planner.ToneOf(after,start)==Tone.Careful,"and careful on the day after it");
        var hand=Healthy(12,start);hand.More.Plan=2;hand.More.Get(start).Breaks=2;Yes(Planner.Next(hand,start,r).Kind!=Kind.Plan,"By hand means no automatic plan");
        hand.More.Get(start).Parts=true;Yes(Planner.Next(hand,start,r).Kind==Kind.Plan,"unless the user divided it today");
        var worked=Healthy(24,start);worked.Get(start).Practice=1;
        for(int i=0;i<300;i++){var w=Planner.Warmup(worked,start,new Random(i),start);if(w.Blocks.Any(b=>b.Ex.Load>1||b.Ex.Timer) || w.Blocks.Count(b=>b.Ex.Load>0)>1)throw new Exception("Heavy break after the circle");}
        Yes(true,"Breaks after the circle are lighter");
        var two=Healthy(12,start);two.More.Off.Add("dog");
        Yes(Planner.Remaining(two,start).SequenceEqual(new[]{"side","seat"}),"An excluded plan exercise is left out");
        two.More.Extra.Add("curl");Yes(Planner.Choice(two,"dog")=="curl","Its equivalent is used when the user added it");
        two.More.Off.Add("side");two.More.Off.Add("seat");two.More.Extra.Clear();Yes(!Planner.Permitted(two,start),"Nothing to offer when everything is excluded");
        two.More.Off.AddRange(Library.All.Select(e=>e.Id).Where(i=>!two.More.Off.Contains(i)).ToList());
        var bare=Planner.Warmup(two,start,r,start);Yes(Math.Abs(bare.CameraSeconds-120)<.01 && bare.Blocks.All(b=>b.Ex.Id=="march"||b.Ex.Id=="sway"),"Excluding everything leaves a calm walk");
    }
    static void CheckFlow(){
        var s=Healthy(12,new DateTime(2026,3,2));
        var x=Planner.Circle(s,new DateTime(2026,3,2),new Random(3));var log=new List<string>();
        var f=new Flow(x){Closed=b=>log.Add(b.Ex.Id+(b.Skipped?"-":""))};double t=0;
        void stand(double sec){double end=f.Earned+sec;int guard=0;while(f.Camera && f.Earned<end-.001 && guard++<9999){t+=.2;f.Confirm(t,"");}}
        Yes(f.Camera && !f.Active,"Nothing runs before the camera sees a standing person");
        f.Tick(1);Yes(f.In==0 && f.Earned==0 && f.TimerSeconds==0,"The timer cannot replace the camera");
        stand(119);Yes(f.Camera && f.Index==2,"Three warm-up movements");
        stand(2);Yes(f.Timer && f.Proof==null && Math.Abs(f.CameraSeconds-120)<.01 && f.Step.Prepare,"After the warm-up the camera is no longer needed");
        double left=f.Left;f.Tick(1);Yes(Math.Abs(left-1-f.Left)<.001 && f.TimerSeconds==0,"Preparation is not counted as exercise");
        f.Paused=true;f.Tick(2);Yes(f.In<1.01 && !f.Active,"Pause of the timer");f.Paused=false;
        f.Tick(30);Yes(f.In<1.01,"Sleep of the computer does not move the timer");
        while(f.Now.Ex.Id=="dog")f.Tick(.2);
        double dog=x.Blocks[3].Counted,seat=x.Blocks[5].Counted;
        Yes(f.Now.Ex.Id=="side" && Math.Abs(f.TimerSeconds-dog)<.3 && log.Last()=="dog","Bird dog is finished: "+f.TimerSeconds.ToString("F1")+" s");
        f.Swap();Yes(f.Now.Ex.Id=="seat" && log.Last()=="side-" && Math.Abs(f.TimerSeconds-dog)<.3,"A refused exercise is skipped without credit");
        while(f.Timer)f.Tick(.2);
        Yes(f.Camera && !f.Confirmed && f.Now.Slow && Math.Abs(f.TimerSeconds-dog-seat)<.4,"The camera is needed again for the last steps");
        f.Tick(2);Yes(f.Earned<120.001,"No time passes until the person is visible");
        stand(21);Yes(f.Finished && Math.Abs(f.CameraSeconds-140)<.01,"Session finished");

        var w=new Session();w.Blocks.Add(Block.Standing(Library.Get("march"),20));w.Blocks.Add(Block.Standing(Library.Get("balance"),30));w.Blocks.Add(Block.Calm(20));
        f=new Flow(w);t=0;stand(27);
        Yes(f.Now.Ex.Id=="balance" && f.Step.Side==-1,"First side");f.Swap();
        Yes(f.Now.Ex.Id=="march" && w.Blocks.Count==4 && Math.Abs(w.Seconds-70)<.001 && Math.Abs(f.Left-43)<.3,"A replaced movement keeps the length of the break");
        stand(60);Yes(f.Finished,"The changed break ends in time");

        var p=Planner.Circle(s,new DateTime(2026,3,2),new Random(3));f=new Flow(p);t=0;stand(60);f.Drop(b=>!b.Camera);
        Yes(p.Blocks.All(b=>b.Camera),"A postponed plan leaves the standing part");stand(300);Yes(f.Finished,"and the break ends normally");
        var jump=new Flow(Planner.Circle(s,new DateTime(2026,3,2),new Random(4)).WithoutCamera());
        for(int i=0;i<jump.S.Blocks.Count;i++){jump.Jump(i);if(jump.Index!=i||!jump.Active)throw new Exception("Jump");jump.Tick(.5);}
        Yes(true,"The example can be rewound");
    }
}
}
#endif
