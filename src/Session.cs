using System;
using System.Collections.Generic;
using System.Linq;
using static Vstan.Lang;
namespace Vstan {
internal enum Kind { Light, Sitting, Mobility, Stability, Plan, Walk, Test }
internal sealed class Cue {
    internal readonly double At;internal readonly string Text;
    internal readonly bool Count;          // counting is dropped when a longer phrase is still being spoken
    internal Cue(double at,string text,bool count=false){At=at;Text=text;Count=count;}
}
// The smallest piece of a session: one hold, one pause, one side.
internal sealed class Stage {
    internal double Seconds;
    internal string Title,Tip,Count="";
    internal int Side;
    internal double From,To,Move=1;        // how far the body is out of its starting position
    internal double Speed=1;               // lets a short check finish in a neutral stance
    internal bool Prepare;                 // time to get ready is not counted as exercise
    internal readonly List<Cue> Voice=new List<Cue>();
    internal double Extent(double t)=>From+(To-From)*Coach.Ease(t/Move);
    internal Stage Say(double at,string text,bool count=false){Voice.Add(new Cue(at,text,count));return this;}
}
internal sealed class Block {
    internal Exercise Ex;
    internal bool Camera,Slow,Skipped,Done;
    internal List<Stage> Stages=new List<Stage>();
    internal string Name,Short;
    internal string Things,Reason;         // the request for the mat and the chair
    internal double Seconds=>Stages.Sum(s=>s.Seconds);
    internal double Counted=>Stages.Where(s=>!s.Prepare).Sum(s=>s.Seconds);
    internal Block(Exercise ex,bool camera){Ex=ex;Camera=camera;Name=ex.Name;Short=ex.Short;}
    // A standing movement. The clock of its stages is the confirmed standing time.
    internal static Block Standing(Exercise ex,double seconds,bool camera=true){
        var b=new Block(ex,camera);
        if(ex.Sides){
            b.Stages.Add(new Stage{Seconds=seconds/2,Title=ex.Name,Tip=ex.Tip,Side=-1,Count=Tr("Left side")}.Say(0,ex.Cue));
            b.Stages.Add(new Stage{Seconds=seconds/2,Title=ex.Name,Tip=ex.Tip,Side=1,Count=Tr("Right side")}.Say(0,ex.Half));
        }else b.Stages.Add(new Stage{Seconds=seconds,Title=ex.Name,Tip=ex.Tip}.Say(0,ex.Cue));
        return b;
    }
    // Asks for the things that are needed on the floor: one more line for the voice and the same words on the screen.
    // A new request replaces the previous one.
    internal Block Remind(string things,string reason=""){
        const double at=4.6;Things=things;Reason=reason;bool steps=Ex.Id=="march";
        string lead=steps?Tr("March at a comfortable pace."):Ex.Id=="sway"?Tr("Gently shift your weight."):Ex.Tip;
        string ask=Tr("Set out {0}.",things);
        var s=Stages[0];s.Tip=lead+" "+ask;s.Voice.RemoveAll(v=>v.At==at);
        s.Voice.Add(new Cue(at,(steps?Tr("While you march, set out {0}.",things):ask)+(reason==""?"":" "+reason)));return this;
    }
    internal static Block Calm(double seconds,bool camera=true){
        var b=new Block(Library.Get("march"),camera){Slow=true,Name=Tr("Easy steps")};
        b.Stages.Add(new Stage{Seconds=seconds,Title=b.Name,Tip=Tr("March in place again. You can slow down. Breathe freely and let your shoulders drop.")}
            .Say(0,Tr("March in place again. Breathe calmly.")));
        return b;
    }
}
internal sealed class Session {
    internal Kind Kind;
    internal string Title="",Intro="";
    internal string Theme="";              // the same in every language
    internal bool Break=true;              // counts as a break and restarts the work timer
    internal bool Part;                    // one part of the plan instead of the whole circle
    internal int Load;
    internal readonly List<Block> Blocks=new List<Block>();
    internal double Seconds=>Blocks.Sum(b=>b.Seconds);
    internal double CameraSeconds=>Blocks.Where(b=>b.Camera).Sum(b=>b.Seconds);
    internal double TimerSeconds=>Blocks.Where(b=>!b.Camera).Sum(b=>b.Counted);
    internal bool HasTimer=>Blocks.Any(b=>!b.Camera);
    internal bool HasCamera=>Blocks.Any(b=>b.Camera);
    internal string Ids=>string.Join(",",Blocks.Select(b=>b.Ex.Id));
    // Without a calibrated camera a voluntary session still works, but everything is timed.
    internal Session WithoutCamera(){foreach(var b in Blocks)b.Camera=false;return this;}
}
// Position inside a session. It has two clocks and never mixes them: confirmed standing time comes
// from Proof, floor exercises advance with the timer. Hardware and windows stay outside.
internal sealed class Flow {
    internal readonly Session S;
    internal int Index,Piece;              // block and stage
    internal double In;                    // seconds inside the stage
    internal Proof Proof;                  // only while the camera confirms the position
    internal double CameraSeconds,TimerSeconds;
    internal bool Paused,Finished;
    internal Action<Block> Closed;         // a block was completed or skipped
    int first,last;                        // blocks confirmed by the current run of the camera
    double counted;                        // timer seconds of the current block already added
    internal Flow(Session s){S=s;Enter(0);}
    internal Block Now=>S.Blocks[Math.Min(Index,S.Blocks.Count-1)];
    internal Stage Step=>Now.Stages[Math.Min(Piece,Now.Stages.Count-1)];
    internal Block Next=>Index+1<S.Blocks.Count?S.Blocks[Index+1]:null;
    internal bool Camera=>!Finished && Proof!=null;
    internal bool Timer=>!Finished && Proof==null;
    // Movement is shown and spoken only while its clock is running.
    internal bool Active=>Finished?false:Proof!=null?Proof.Advancing:!Paused;
    internal bool Confirmed=>Proof!=null && Proof.Verified;
    internal double Earned=>CameraSeconds+(Proof?.Seconds??0);
    internal double BlockIn{get{double t=In;for(int i=0;i<Piece;i++)t+=Now.Stages[i].Seconds;return t;}}
    internal double Left{get{
        if(Finished)return 0;
        double t=Now.Seconds-BlockIn;for(int i=Index+1;i<S.Blocks.Count;i++)t+=S.Blocks[i].Seconds;return Math.Max(0,t);
    }}
    // The last block that is already being confirmed by the camera. New blocks may only be added after it.
    internal int Fixed=>Proof!=null?last:Index;
    // Standing blocks that now follow the current ones belong to the same confirmation.
    internal void Join(){
        if(Proof==null)return;
        while(last+1<S.Blocks.Count && S.Blocks[last+1].Camera)last++;
        double sum=0;for(int i=first;i<=last;i++)sum+=S.Blocks[i].Seconds;
        Proof.Target=sum;Rules();
    }
    void Enter(int n){
        Index=n;Piece=0;In=0;counted=0;Paused=false;
        if(n>=S.Blocks.Count){Finished=true;Proof=null;return;}
        if(!S.Blocks[n].Camera){Proof=null;return;}
        first=last=n;while(last+1<S.Blocks.Count && S.Blocks[last+1].Camera)last++;
        double sum=0;for(int i=first;i<=last;i++)sum+=S.Blocks[i].Seconds;
        Proof=new Proof(sum);Rules();
    }
    // Every movement has its own tolerance. It also applies right after the previous one, while the body returns.
    void Rules(){
        if(Proof==null)return;
        var a=Now.Ex.Allow|Allow.Steady|Allow.Rise;      // shoulders may leave the picture at the top in any movement
        if(Index>first && BlockIn<3)a|=S.Blocks[Index-1].Ex.Allow;
        Proof.Allow=a;
        double end=0;for(int i=first;i<=Index;i++)end+=S.Blocks[i].Seconds;
        Proof.Barrier=end;
    }
    internal void Observe(double time,Calibration c,Body b){if(Proof==null)return;Proof.Observe(time,c,b);Locate();}
    internal void Confirm(double time,string reason){if(Proof==null)return;Proof.Observe(time,reason);Locate();}
    void Locate(){
        if(Proof==null)return;
        double t=Proof.Seconds;int b=first;
        while(b<last && t>=S.Blocks[b].Seconds-.000001){t-=S.Blocks[b].Seconds;b++;}
        int s=0;var st=S.Blocks[b].Stages;
        while(s<st.Count-1 && t>=st[s].Seconds-.000001){t-=st[s].Seconds;s++;}
        for(int i=Index;i<b;i++)Close(S.Blocks[i]);
        Index=b;Piece=s;In=Math.Max(0,Math.Min(t,st[s].Seconds));Rules();
        if(Proof.Done){CameraSeconds+=Proof.Seconds;Close(S.Blocks[last]);Enter(last+1);}
    }
    void Close(Block b){if(b.Done||b.Skipped)return;b.Done=true;Closed?.Invoke(b);}
    // Only the timer uses real time. Long gaps mean that the computer slept, so they are ignored.
    internal void Tick(double dt){
        if(!Timer || Paused || dt<=0 || dt>2.8)return;
        In+=dt;
        while(!Finished && Proof==null){
            var st=Step;
            double here=Math.Min(In,st.Seconds);
            if(!st.Prepare){
                double before=0;for(int i=0;i<Piece;i++)if(!Now.Stages[i].Prepare)before+=Now.Stages[i].Seconds;
                double add=before+here-counted;if(add>0){TimerSeconds+=add;counted+=add;}
            }
            if(In<st.Seconds)return;
            double rest=In-st.Seconds;
            if(Piece+1<Now.Stages.Count){Piece++;In=rest;continue;}
            Close(Now);Enter(Index+1);
            if(Timer)In=rest;
        }
    }
    // Replaces an unpleasant standing movement with steps. A timed exercise is skipped as a whole.
    internal void Swap(){
        if(Finished)return;
        var now=Now;
        if(Proof==null){now.Skipped=true;Closed?.Invoke(now);Enter(Index+1);return;}
        Proof.Settle();Locate();
        double done=BlockIn,left=now.Seconds-done;
        now.Skipped=true;Closed?.Invoke(now);
        bool fresh=done<.5;
        var steps=Block.Standing(Library.Get(now.Ex.Id=="march"?"sway":"march"),fresh?now.Seconds:left);
        if(fresh)S.Blocks[Index]=steps;
        else{
            now.Stages=new List<Stage>{new Stage{Seconds=done,Title=now.Name,Tip=now.Ex.Tip}};
            S.Blocks.Insert(Index+1,steps);last++;
        }
        Locate();
    }
    // Seeking is available in the example only.
    internal void Jump(int n){Finished=false;Paused=false;Enter(Math.Max(0,Math.Min(n,S.Blocks.Count-1)));}
    // Keeps the finished pieces and moves the rest of the plan to another break.
    internal void Drop(Func<Block,bool> which){
        for(int i=S.Blocks.Count-1;i>Math.Max(Index,Proof!=null?last:Index);i--)if(which(S.Blocks[i]))S.Blocks.RemoveAt(i);
    }
}
}
