using System;
using System.Collections.Generic;
using System.Linq;
using static Vstan.Lang;
namespace Vstan {
internal enum Tone { Gentle, Careful, Fine }
internal sealed class Theme {
    internal readonly Kind Kind;internal readonly string Id;           // the English title, it is remembered in the history
    readonly string hello;
    internal string Title=>Tr(Id);internal string Hello=>Tr(hello);
    internal readonly double Weight;internal readonly bool Mild;       // Mild themes are suitable for a bad day
    internal bool Evening;                                             // more often after seven in the evening
    internal readonly string[][] Slots;
    internal Theme(Kind kind,string title,string greeting,double weight,bool mild,params string[] slots){
        Kind=kind;Id=title;hello=greeting;Weight=weight;Mild=mild;Slots=slots.Select(s=>s.Split('|')).ToArray();
    }
}
// Decides what the next break contains. The limits of the 30-day plan stay in Store.Load and Plan.
internal static class Planner {
    internal static readonly Theme[] Themes={
        new Theme(Kind.Light,Mark("Easy warm-up"),Mark("An easy warm-up."),1,false,"shoulders|chest|reach","heels|rock","hipside|hipback|sway","sidestep|stride"),
        new Theme(Kind.Light,Mark("Loosen the legs"),Mark("Let’s loosen the legs."),1,false,"heels|rock","sidestep|hipside","sway|balance","hipback|rock"),
        new Theme(Kind.Light,Mark("A walk in place"),Mark("Just a walk in place."),.9,true,"stride|sidestep","rock|sway|reach","sidestep|stride|shoulders"),
        new Theme(Kind.Sitting,Mark("After a long sit"),Mark("Let’s straighten up after sitting."),1.25,false,"reach","hipopen","chest|shoulders","hipback|heels"),
        new Theme(Kind.Sitting,Mark("Open the shoulders"),Mark("Let’s open the shoulders."),1.05,true,"shoulders|chest","rock|sway","reach","stride|sidestep|chest"),
        new Theme(Kind.Mobility,Mark("Mobile hips"),Mark("Let’s loosen the hips."),1.05,false,"hipside|hipback","pelvic|sway","hipopen","sidestep|rock"),
        new Theme(Kind.Mobility,Mark("Gentle mobility"),Mark("Gentle mobility."),1.2,false,"cat|hinge|pelvic","reach|chest","pelvic|sway|breath","rock|shoulders"),
        new Theme(Kind.Stability,Mark("Steadiness"),Mark("Let’s work on steadiness."),1,false,"balance","hipside|hipback","sway|breath","heels|rock"),
        new Theme(Kind.Mobility,Mark("Smooth movements"),Mark("Smooth movements without effort."),.35,true,"reach|chest","sway|rock","sidestep|shoulders","rock|breath"),
        new Theme(Kind.Light,Mark("A quiet break"),Mark("A quiet break."),.5,true,"sway|rock","breath","shoulders|chest","rock|reach"){Evening=true}
    };
    static readonly HashSet<string> mild=new HashSet<string>{"march","sway","shoulders","chest","reach","breath","rock"};
    // Repetitions of the same muscle work during one day.
    static readonly Dictionary<string,int> daily=new Dictionary<string,int>{
        {"heels",4},{"hipside",4},{"hipback",4},{"balance",4},{"hipopen",4},{"pelvic",4},{"hinge",1},{"cat",1}};
    const int HipLimit=6;
    internal const int MaxLater=3;         // how many times the plan can be postponed in one day
    // The circle of the plan already is the work of this day. Later breaks are lighter.
    internal static bool Worked(Store s,DateTime day)=>s.Find(day).Practice>0||Begun(s,day);
    static readonly string[] hello={Mark("Time to stand up."),Mark("Up we get."),Mark("Time to move."),Mark("Time for a warm-up.")};

    internal static Tone ToneOf(Store s,DateTime day){
        var d=s.Find(day);
        if(d.Sharp || d.Other || d.Stopped || d.Morning==2 || d.Level>=4)return Tone.Gentle;
        // A flare-up yesterday counts until the diary says that today is better.
        var y=s.Find(day.AddDays(-1));
        if((d.Morning<0 || d.Level<0) && (y.Sharp || y.Stopped || y.Morning==2 || y.Level>=4))return Tone.Gentle;
        // Without an entry for today the load is not raised. The same applies the day after a flare-up.
        return s.Load(day)>=1?Tone.Fine:Tone.Careful;
    }
    internal static bool Allowed(Store s,DateTime day,Exercise e,Tone tone){
        if(s.More.Off.Contains(e.Id) || e.Plan || e.Extra)return false;
        if(tone==Tone.Gentle)return mild.Contains(e.Id) || e.Id=="sidestep" && !s.Find(day).Sharp;
        if(e.Load>1 || e.Floor){
            if(tone!=Tone.Fine || Worked(s,day))return false;
            // Bending returns in the third week and only after four calm sessions, exactly as in the plan.
            if(e.Id=="hinge" && s.Load(day)<3)return false;
        }
        var t=s.More.Find(day);
        if(daily.TryGetValue(e.Id,out int max) && t.Times(e.Id)>=max)return false;
        return !Hip(e) || HipsToday(s,day)<HipLimit;
    }
    static bool Hip(Exercise e)=>e.Zone==Zone.Hips||e.Zone==Zone.Balance;
    static int HipsToday(Store s,DateTime day){var t=s.More.Find(day);return t.Times("hipside")+t.Times("hipback")+t.Times("balance");}
    // Breaks since the exercise was used. The most recent break is 0.
    static int Age(List<Past> history,string id){
        for(int i=history.Count-1,n=0;i>=0;i--,n++)if(history[i].Has(id))return n;
        return 99;
    }
    static double Weight(Store s,Exercise e){
        var h=s.More.History;int age=Age(h,e.Id);
        double w=age==0?.08:age==1?.4:age==2?.75:age<8?1:1.5;
        // The group that worked in the previous break rests now.
        if(e.Load>0 && h.Count>0 && h[h.Count-1].Items.Any(id=>Library.Has(id) && Library.Get(id).Load>0 && Library.Get(id).Zone==e.Zone))w*=.3;
        return w;
    }
    static T Pick<T>(IList<T> from,Func<T,double> weight,Random r)where T:class{
        double sum=from.Sum(weight);if(sum<=0)return null;
        double x=r.NextDouble()*sum;foreach(var v in from){x-=weight(v);if(x<0)return v;}
        return from[from.Count-1];
    }
    internal static Session Next(Store s,DateTime day,Random r,DateTime? clock=null){
        if((s.More.Plan!=2 || s.More.Find(day).Parts) && Ready(s,day))return Circle(s,day,r,s.More.Plan==1||s.More.Find(day).Parts||Begun(s,day));
        return Warmup(s,day,r,clock??DateTime.Now);
    }

    // ---- everyday breaks ----
    internal static Session Warmup(Store s,DateTime day,Random r,DateTime clock){
        var tone=ToneOf(s,day);var h=s.More.History;
        double total=s.BreakMinutes*60;
        Session best=null;double bestScore=double.MaxValue;
        for(int i=0;i<60;i++){
            var themes=Themes.Where(t=>tone!=Tone.Gentle||t.Mild).ToList();
            double weigh(Theme t){
                double w=t.Weight;
                if(h.Count>0 && h[h.Count-1].Title==t.Id)w*=.02;
                if(h.Count>1 && h[h.Count-2].Title==t.Id)w*=.2;
                if(h.Count>0 && h[h.Count-1].Kind==t.Kind.ToString())w*=.35;
                if(t.Evening && clock.Hour>=19)w*=2.4;
                return w;
            }
            var made=Build(s,day,tone,Pick(themes,weigh,r),total,r);
            if(made==null)continue;
            double score=Repeats(h,made);
            if(score<bestScore){bestScore=score;best=made;}
            if(score==0)break;
        }
        return best??Fallback(total);
    }
    // 0 means that neither the order nor the set of movements was used recently.
    static double Repeats(List<Past> h,Session s){
        var set=Middle(s.Ids.Split(','));double score=0;
        for(int i=h.Count-1,n=0;i>=0&&n<24;i--,n++){
            if(h[i].Ids==s.Ids)score+=24-n;
            if(n<8 && Middle(h[i].Items).SetEquals(set))score+=8-n;
        }
        return score;
    }
    static HashSet<string> Middle(IEnumerable<string> ids)=>new HashSet<string>(ids.Where(i=>i!="march"));
    static Session Build(Store s,DateTime day,Tone tone,Theme theme,double total,Random r){
        var pool=new List<Exercise>();double used=0;int work=0;
        foreach(var slot in theme.Slots){
            var options=slot.Select(Library.Get).Where(e=>Allowed(s,day,e,tone) && !pool.Contains(e)
                && (e.Load==0 || work<(Worked(s,day)?1:2)) && (!Hip(e) || HipsToday(s,day)+pool.Count(Hip)<HipLimit) && (e.Zone==Zone.Walk || pool.All(p=>p.Zone!=e.Zone || p.Load+e.Load==0))).ToList();
            if(options.Count==0)continue;
            var e1=Pick(options,e=>Weight(s,e),r);if(e1==null)continue;
            double cost=Cost(e1);
            if(used+cost>total-35)continue;
            pool.Add(e1);used+=cost;if(e1.Load>0)work++;
            if(used>=total*(total>150?.62:.58))break;
        }
        if(pool.Count<2)return null;
        // Movements from one group never follow each other. A floor exercise goes first, breathing goes last.
        for(int i=0;i<12;i++){
            pool=pool.OrderBy(e=>e.Floor?-1:e.Id=="breath"?2:r.NextDouble()).ToList();
            if(!pool.Zip(pool.Skip(1),(a,b)=>a.Zone==b.Zone).Any(x=>x))break;
        }
        var session=new Session{Kind=theme.Kind,Theme=theme.Id,Title=theme.Title,Intro=Tr(hello[r.Next(hello.Length)])+" "+theme.Hello};
        double rest=total-used;
        // A longer break adds walking, never extra repetitions.
        Block stroll=null;
        if(rest>78){
            var walk=new[]{"stride","sidestep","march"}.Select(Library.Get).Where(e=>Allowed(s,day,e,tone) && !pool.Contains(e)).ToList();
            if(walk.Count>0){stroll=Block.Standing(Pick(walk,e=>Weight(s,e),r),28);rest-=28;}
        }
        double start=Math.Round(Math.Max(18,Math.Min(rest-15,rest*.56)));
        var opening=new[]{"march","stride","sidestep"}.Select(Library.Get).Where(e=>Allowed(s,day,e,tone) && !pool.Contains(e) && stroll?.Ex!=e).ToList();
        var first=opening.Count==0?Library.Get("march"):Pick(opening,e=>e.Id=="march"?1.1:.65,r);
        session.Blocks.Add(Block.Standing(first,start));
        if(pool.Any(e=>e.Floor))session.Blocks[0].Remind(Tr("a mat"),Tr("An exercise on the floor comes next."));
        int half=pool.Count/2;
        for(int i=0;i<pool.Count;i++){
            if(stroll!=null && i==Math.Max(1,half))session.Blocks.Add(stroll);
            session.Blocks.Add(pool[i].Floor?Doses.Cat():Block.Standing(pool[i],pool[i].Seconds));
        }
        // Every break ends calmly: slow steps, shifting the weight or breathing.
        double end=rest-start;
        var close=new[]{"sway","breath"}.Select(Library.Get).Where(e=>Allowed(s,day,e,tone) && !pool.Contains(e) && (e.Id!="breath" || end>=18)).ToList();
        var final=r.NextDouble()<.48?Pick(close,e=>Weight(s,e),r):null;
        session.Blocks.Add(final!=null?Block.Standing(final,end):Block.Calm(end));
        return session;
    }
    static double Cost(Exercise e)=>e.Id=="cat"?Doses.Cat().Counted:e.Seconds;
    static Session Fallback(double total){
        var s=new Session{Kind=Kind.Light,Title=Tr("A walk in place"),Intro=Tr("Time to stand up. Just a walk in place.")};
        s.Blocks.Add(Block.Standing(Library.Get("march"),total*.4));s.Blocks.Add(Block.Standing(Library.Get("sway"),20));
        s.Blocks.Add(Block.Calm(total*.6-20));return s;
    }

    // ---- exercises of the 30-day plan ----
    internal static readonly string[] Slots={"dog","side","seat"};
    // The exercise for a slot: the main one, its equivalent, or nothing if the user refused both.
    internal static string Choice(Store s,string slot){
        string twin=Library.Twin(slot);bool main=!s.More.Off.Contains(slot),extra=twin!=null && s.More.Extra.Contains(twin);
        if(main && extra){
            // Both are switched on: take turns between the sessions.
            int a=s.More.LastUse(slot),b=s.More.LastUse(twin);return b<a?twin:slot;
        }
        return main?slot:extra?twin:null;
    }
    internal static List<string> Remaining(Store s,DateTime day){
        var t=s.More.Find(day);
        return Slots.Where(k=>!t.Blocks.Contains(k) && !t.Skipped.Contains(k) && Choice(s,k)!=null).ToList();
    }
    internal static string SlotOf(string id)=>id=="curl"?"dog":id=="bridge"?"seat":id;
    internal static bool Begun(Store s,DateTime day)=>s.More.Find(day).Blocks.Count>0;
    // The rules of the plan: a training day, an entry in the diary, a good condition, rest since yesterday,
    // one circle a day.
    internal static bool Permitted(Store s,DateTime day)=>
        Plan.Active(s.Index(day)) && s.Load(day)>=0 && s.Find(day).Practice==0 && s.Find(day.AddDays(-1)).Practice==0
        && s.More.Find(day.AddDays(-1)).Blocks.Count==0 && Remaining(s,day).Count>0;
    // Offered after at least one ordinary break. Parts are separated by an ordinary break.
    internal static bool Ready(Store s,DateTime day){
        var t=s.More.Find(day);
        if(!Permitted(s,day) || t.Breaks<1 || t.Later>=MaxLater)return false;
        var h=s.More.History;
        return h.Count==0 || h[h.Count-1].Kind!=Kind.Plan.ToString();
    }
    internal static Session Circle(Store s,DateTime day,Random r,bool part=false){
        int load=Math.Max(0,s.Load(day));
        var left=Remaining(s,day);if(part)left=left.Take(1).ToList();
        var picked=left.Select(k=>Choice(s,k)).ToList();
        bool mat=picked.Any(k=>k!="seat");
        var session=new Session{Kind=Kind.Plan,Part=part,Load=load,Title=part?Tr("Part of the plan session"):Tr("Plan session"),
            Intro=part?Tr("Time to stand up. Now comes a part of the plan session."):Tr("Time to stand up. Plan session today.")};
        // The plan asks for two minutes of walking before the full circle.
        double warm=left.Count>=2?120:45;
        if(warm>100){
            var mid=new[]{"sidestep","shoulders","sway"}.Select(Library.Get).Where(e=>!s.More.Off.Contains(e.Id)).ToList();
            var extra=mid.Count==0?null:Pick(mid,e=>Weight(s,e),r);
            session.Blocks.Add(Block.Standing(Library.Get("march"),50));
            if(extra!=null)session.Blocks.Add(Block.Standing(extra,20));
            session.Blocks.Add(s.More.Off.Contains("stride")||load==0?Block.Calm(extra!=null?50:70):Block.Standing(Library.Get("stride"),extra!=null?50:70));
        }else session.Blocks.Add(Block.Standing(Library.Get("march"),warm));
        // The voice asks for the things, the same words stay on the screen, and there is a reminder before the floor.
        Prepare(session.Blocks[0],picked);
        var edge=session.Blocks.Last().Stages.Last();
        if(session.Blocks.Count>1)edge.Say(edge.Seconds-9,mat?Tr("Floor exercises are coming up. Put the mat nearby."):Tr("Sit to stand is coming up. Put the chair nearby."));
        bool first=true;string before=null;
        foreach(var id in picked){session.Blocks.Add(Doses.Make(id,load,first,before));first=false;before=id;}
        session.Blocks.Add(Block.Calm(20));
        return session;
    }
    internal static void Prepare(Block b,IList<string> floor){
        bool chair=floor.Contains("seat"),mat=floor.Any(k=>k!="seat");
        b.Remind(mat&&chair?Tr("a mat and a sturdy chair without wheels"):mat?Tr("a mat"):Tr("a sturdy chair without wheels"));
    }
    internal static Session Walking(){
        var s=new Session{Kind=Kind.Walk,Title=Tr("A calm walk"),Break=false,Intro=Tr("A calm walk. Five minutes. You can walk around the room.")};
        var b=new Block(Library.Get("march"),false){Name=Tr("A calm walk"),Short=Tr("Walk")};
        b.Stages.Add(new Stage{Seconds=300,Title=b.Name,Tip=Tr("Walk the way you like. Stop if the pain gets worse. You can finish early.")}
            .Say(120,Tr("Two minutes done.")).Say(240,Tr("One minute left.")));
        s.Blocks.Add(b);return s;
    }
    // Camera checks use the widest movements, five seconds each.
    internal static Session Trial(bool moving){
        var s=new Session{Kind=Kind.Test,Break=false,Title=moving?Tr("Movement test"):Tr("Standing test"),
            Intro=moving?Tr("Movement test. Stand as you did in the setup."):Tr("Camera test. Stand for five seconds.")};
        foreach(var id in moving?new[]{"march","reach","balance","hipopen","heels"}:new[]{"march"}){
            var b=Block.Standing(Library.Get(id),5);
            if(b.Stages.Count>1){b.Stages.RemoveAt(1);b.Stages[0].Seconds=5;b.Stages[0].Count="";}
            foreach(var g in b.Stages){g.Voice.Clear();if(moving)g.Say(0,b.Name+".");g.Speed=id=="reach"?1.2:id=="heels"?2/3d:1;}
            s.Blocks.Add(b);
        }
        return s;
    }
}
// Timed exercises with a complete voice script, so nobody has to look at the screen from the floor.
// Repetitions come from the plan and depend on the load that Store.Load allows today.
internal static class Doses {
    internal static int Dog(int load)=>load==0?2:load==1?3:4;
    internal static int Side(int load)=>load==0?1:load<=2?2:3;
    internal static double SideHold(int load)=>load==0?3:5;
    internal static int Seat(int load)=>load==0?3:load<4?5:Math.Min(10,load+2);
    internal static int Bridge(int load)=>load==0?3:load<4?5:Math.Min(8,load+1);
    internal static int Curl(int load)=>load<=1?2:3;
    static readonly string[] nth={Mark("First|count"),Mark("Second"),Mark("Third"),Mark("Fourth"),Mark("Fifth"),Mark("Sixth"),Mark("Seventh"),Mark("Eighth"),Mark("Ninth"),Mark("Tenth")};
    static readonly string[] tick={"",Mark("one"),Mark("two"),Mark("three"),Mark("four"),Mark("five")};
    // The numbers come a little after the full second: the command before them starts with a small delay as well.
    static Stage Countdown(this Stage s,int seconds,int from){
        for(int k=from;k<seconds;k++)s.Say(k+.2,Tr(tick[Math.Min(5,seconds-k)]),true);return s;
    }
    static string Rep(int i,int of)=>Tr("Rep {0} of {1}",i,of);
    static string Turn(int i,int of)=>i+1==of?Tr("Last one."):Tr("{0} rep.",Tr(nth[i]));
    internal static Block Make(string id,int load,bool first=true,string before=null){
        switch(id){
            case "dog":return Diagonals(load,first);
            case "side":return Plank(load,first);
            case "seat":return Chair(load,first,before);
            case "bridge":return Glutes(load,first);
            case "curl":return Head(load,first);
            default:return Cat();
        }
    }
    static Stage Ready(double seconds,string title,string tip,int side=0)=>new Stage{Seconds=seconds,Title=title,Tip=tip,Prepare=true,Count=Tr("Get ready"),Side=side};
    static Block Diagonals(int load,bool first){
        var b=new Block(Library.Get("dog"),false);int reps=Dog(load);
        string a=Tr("Right arm, left leg"),z=Tr("Left arm, right leg");
        b.Stages.Add(Ready(22,Tr("On hands and knees"),Tr("Knees under your hips, palms under your shoulders. If it is hard, keep both hands on the floor."))
            .Say(0,first?Tr("The camera is off. Follow my voice."):Tr("Rest.")).Say(3.9,Tr("Get on your hands and knees. Palms under your shoulders, knees under your hips."))
            .Say(9.6,Tr("Keep your back flat. If it is hard, move only the leg.")).Say(15.8,Tr("Get ready. You will reach the right arm forward and the left leg back.")));
        for(int i=1;i<=reps;i++)for(int k=0;k<2;k++){
            string now=k==0?a:z,next=k==0?z:a;bool last=i==reps&&k==1;
            b.Stages.Add(new Stage{Seconds=5,Title=now,Tip=b.Ex.Tip,Side=k==0?1:-1,Count=Rep(i,reps),From=0,To=1,Move=1.1}.Say(0,Tr("Reach.")).Countdown(5,1));
            if(!last)b.Stages.Add(new Stage{Seconds=5,Title=Tr("Switch sides"),Tip=Tr("Smoothly bring the hand and the knee back to the floor. Now the other side."),Side=k==0?1:-1,
                Count=Rep(k==0?i:i+1,reps),From=1,To=0,Move=1}.Say(0,k==0?Tr("Down. {0}.",next):i+1==reps?Tr("Down. Last one. {0}.",next):Tr("Down. {0} rep. {1}.",Tr(nth[i]),next)));
        }
        return b;
    }
    static Block Plank(int load,bool first){
        var b=new Block(Library.Get("side"),false);int reps=Side(load);double hold=SideHold(load);
        b.Stages.Add(Ready(35,Tr("Rest and lie on your side"),Tr("Lie on your left side with your knees bent. Elbow under your shoulder. Do the plank from the knees."),-1)
            .Say(0,first?Tr("The camera is off. Follow my voice."):Tr("Lie down and rest.")).Say(4.5,Tr("Lie on your left side. Bend your knees and put your elbow under your shoulder."))
            .Say(13,Tr("You can put a towel under the elbow.")).Say(20,Tr("Lift your hips so shoulder, hip and knee are in line. If you feel a sharp pain, come down at once."))
            .Say(31.5,Tr("Get ready.")));
        for(int k=0;k<2;k++){
            int side=k==0?-1:1;string title=k==0?Tr("On the left side"):Tr("On the right side");
            if(k==1){
                string turn=Tr("Without jerking. Lean on your right forearm. Put a towel under the elbow if you need one.");
                b.Stages.Add(new Stage{Seconds=2,Title=Tr("Lower your hips"),Tip=turn,Side=-1,Count=Tr("Changing sides"),From=1,To=0,Move=1}.Say(0,Tr("Lower your hips. Turn onto your right side, without jerking.")));
                b.Stages.Add(new Stage{Seconds=16,Title=Tr("Turn onto your right side"),Tip=turn,Side=1,Count=Tr("Changing sides")}.Say(6,Tr("Elbow under your shoulder, knees bent.")).Say(12.5,Tr("Get ready.")));
            }
            for(int i=1;i<=reps;i++){
                b.Stages.Add(new Stage{Seconds=hold,Title=title,Tip=b.Ex.Tip,Side=side,Count=Rep(i,reps),From=0,To=1,Move=1}.Say(0,Tr("Lift.")).Countdown((int)hold,1));
                if(i<reps)b.Stages.Add(new Stage{Seconds=7,Title=Tr("Lower your hips"),Tip=Tr("Rest on the same side. Don’t hold your breath."),Side=side,Count=Rep(i+1,reps),From=1,To=0,Move=1}
                    .Say(0,Tr("Lower. Rest and breathe.")).Say(4.8,Turn(i,reps)));
            }
        }
        return b;
    }
    static Block Chair(int load,bool first,string before){
        var b=new Block(Library.Get("seat"),false);int reps=Seat(load);
        b.Stages.Add(Ready(first?22:35,Tr("Moving to the chair"),Tr("Rest. Sit on a sturdy chair without wheels. Feet under your knees."))
            .Say(0,first?Tr("The camera is off. Follow my voice."):Tr("Lie down and rest. Then get up from the floor slowly."))
            .Say(first?3.9:9,Tr("Sit on a sturdy chair without wheels. Feet under your knees."))
            .Say(first?10:18,Tr("Lean slightly forward from the hips. Use your hands if needed.")).Say(first?18:30.5,Tr("Get ready.")));
        for(int i=1;i<=reps;i++){
            b.Stages.Add(new Stage{Seconds=3,Title=Tr("Stand up smoothly"),Tip=Tr("Lean slightly forward from the hips. You can push off with your hands."),Count=Rep(i,reps),From=0,To=1,Move=2.5}
                .Say(0,i==1?Tr("Stand up."):i==reps?Tr("Last one. Stand up."):Tr("{0} rep. Stand up.",Tr(nth[i-1]))));
            b.Stages.Add(new Stage{Seconds=4,Title=Tr("Sit down slowly"),Tip=Tr("Move your hips back. Control the movement all the way to the chair."),Count=Rep(i,reps),From=1,To=0,Move=3.5}.Say(0,Tr("Slowly sit down.")));
        }
        return b;
    }
    internal static Block Cat(){
        var b=new Block(Library.Get("cat"),false);
        b.Stages.Add(Ready(19,Tr("On hands and knees"),Tr("Knees under your hips, palms under your shoulders. Lay out a mat or a towel."))
            .Say(0,Tr("The camera is off. Follow my voice.")).Say(3.9,Tr("Get on your hands and knees on the mat. Palms under your shoulders, knees under your hips.")).Say(11,Tr("Move smoothly and only as far as feels comfortable.")));
        for(int i=1;i<=7;i++){
            b.Stages.Add(new Stage{Seconds=3,Title=Tr("Round your back"),Tip=b.Ex.Tip,Count=Rep(i,7),From=0,To=1,Move=2.8}.Say(0,i==1?Tr("Round your back."):i==7?Tr("Last one. Up."):Tr("{0} rep. Up.",Tr(nth[i-1]))));
            b.Stages.Add(new Stage{Seconds=3,Title=Tr("Let your back sink"),Tip=b.Ex.Tip,Count=Rep(i,7),From=1,To=0,Move=2.8}.Say(0,i<3?Tr("Gently down."):Tr("Down.")));
        }
        return b;
    }
    static Block Glutes(int load,bool first){
        var b=new Block(Library.Get("bridge"),false);int reps=Bridge(load);
        b.Stages.Add(Ready(first?24:32,Tr("Lie on your back"),Tr("Knees bent, feet on the floor hip-width apart. Arms along your body."))
            .Say(0,first?Tr("The camera is off. Follow my voice."):Tr("Lie down and rest.")).Say(4,Tr("Lie on your back. Bend your knees and put your feet on the floor."))
            .Say(12,Tr("Lift your hips with your glutes. Don’t arch your lower back.")).Say(first?20:28,Tr("Get ready.")));
        for(int i=1;i<=reps;i++){
            b.Stages.Add(new Stage{Seconds=5,Title=Tr("Lift your hips"),Tip=b.Ex.Tip,Count=Rep(i,reps),From=0,To=1,Move=1.8}
                .Say(0,i==1?Tr("Lift your hips."):i==reps?Tr("Last one. Lift."):Tr("{0} rep. Lift.",Tr(nth[i-1]))).Say(2.6,Tr("Hold.")));
            b.Stages.Add(new Stage{Seconds=4,Title=Tr("Lower smoothly"),Tip=Tr("Lower your hips slowly. Breathe evenly."),Count=Rep(i,reps),From=1,To=0,Move=2.4}.Say(0,Tr("Smoothly down.")));
        }
        return b;
    }
    static Block Head(int load,bool first){
        var b=new Block(Library.Get("curl"),false);int reps=Curl(load);
        b.Stages.Add(Ready(30,Tr("Lie on your back"),Tr("Left leg bent, right leg straight. Palms under your lower back."),-1)
            .Say(0,first?Tr("The camera is off. Follow my voice."):Tr("Lie down and rest.")).Say(4,Tr("Lie on your back. Bend your left leg and stretch out the right one. Palms under your lower back."))
            .Say(13,Tr("Lift your head and shoulders only a little. Keep your lower back and neck still.")).Say(26,Tr("Get ready.")));
        for(int k=0;k<2;k++){
            if(k==1){
                string change=Tr("Bend your right leg and stretch out the left one. Palms stay under your lower back.");
                b.Stages.Add(new Stage{Seconds=2,Title=Tr("Lower your head"),Tip=change,Side=-1,Count=Tr("Changing legs"),From=1,To=0,Move=1}.Say(0,Tr("Lower your head. Now bend your right leg and stretch out the left one.")));
                b.Stages.Add(new Stage{Seconds=8,Title=Tr("Switch legs"),Tip=change,Side=1,Count=Tr("Changing legs")}.Say(5,Tr("Get ready.")));
            }
            for(int i=1;i<=reps;i++){
                b.Stages.Add(new Stage{Seconds=5,Title=Tr("Lift your head a little"),Tip=b.Ex.Tip,Side=k==0?-1:1,Count=Rep(i,reps),From=0,To=1,Move=1.1}.Say(0,Tr("Lift a little.")).Countdown(5,1));
                if(i<reps)b.Stages.Add(new Stage{Seconds=5,Title=Tr("Lower your head"),Tip=Tr("Rest and breathe evenly."),Side=k==0?-1:1,Count=Rep(i+1,reps),From=1,To=0,Move=1}.Say(0,Tr("Down. Rest.")).Say(3.4,Turn(i,reps)));
            }
        }
        return b;
    }
}
}
