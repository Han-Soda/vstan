#if QA
using System;
using System.Linq;
namespace Vstan {
internal sealed partial class Shell {
    static Body Landmarks(Calibration c,double dy=0,double dh=0,double dx=0,int knees=0,double conf=.84,double arm=.84,double pelvis=.84,double scale=1){
        int w=(int)Math.Round(c.Aspect*540),h=540;
        double side=Math.Max(w,h);
        float[] p=new float[51];
        void mark(int i,double x,double y,double score){
            p[3*i]=(float)((y*h+(side-h)*.5)/side);p[3*i+1]=(float)((x*w+(side-w)*.5)/side);p[3*i+2]=(float)score;
        }
        double width=c.StandWidth*scale,hip=c.StandHip+dh;
        mark(5,.50+dx-width*.5,c.StandY+dy,Math.Min(arm,conf));
        mark(6,.50+dx+width*.5,c.StandY+dy+.004,conf);
        mark(11,.50+dx-width*.34,hip,Math.Min(conf,pelvis));mark(12,.50+dx+width*.34,hip,conf);
        mark(13,.50+dx-width*.32,hip+(knees==0?.255:.03),conf);
        mark(14,.50+dx+width*.32,hip+(knees==1?1.2:knees==2?.025:.255),conf);
        return Body.Read(p,w,h);
    }
    static Session Classic(){
        var s=new Session{Title="Classic"};
        foreach(var id in new[]{"march","heels","shoulders","sway"})s.Blocks.Add(Block.Standing(Library.Get(id),id=="march"?30:20));
        s.Blocks.Add(Block.Calm(30));return s;
    }
    // A plain warm-up of marching, heel raises, shoulder rolls and weight shifts on synthetic landmarks, then the basic rules of standing one by one.
    static void CheckMotion(){
        int frames=0,passed=0,oldReject=0;
        foreach(double aspect in new[]{1.0,4d/3,16d/9})
        foreach(double separation in new[]{.10,.18,.39})
        foreach(double hz in new[]{3.5,5,6}) {
            var c=new Calibration{Aspect=aspect,StandY=.235,StandHip=.625,SitY=.235+separation,
                StandWidth=.26/aspect,SitWidth=.42/aspect,DeviceId="fixture"};
            var flow=new Flow(Classic());
            for(double t=0;t<125;t+=1/hz){
                var motion=flow.Now.Ex.Motion;
                double cycle=Math.Sin(t*4.5),floatY=0,shift=0,dy=0;
                int knees=0;
                if(flow.Confirmed){
                    if(motion==Motion.March){
                        floatY=-.022*Math.Abs(cycle);shift=.016*cycle;
                        if(cycle>.76)knees=1;
                    }else if(motion==Motion.Heels) floatY=-.068*(1+Math.Sin(t*2.7))*.5;
                    else if(motion==Motion.Shoulders)dy=.049*Math.Sin(t*2);
                    else if(motion==Motion.Sway)shift=.066*Math.Sin(t*1.6);
                }
                var b=Landmarks(c,floatY+dy+.007*Math.Sin(t*8),floatY,shift,knees,
                   arm:t>1.3 && frames%23==9?.165:.72,pelvis:t>1.3 && frames%23==19?.14:.81,
                   scale:1+.08*cycle);
                if(c.Classify(b)!="")oldReject++;
                flow.Observe(t,c,b);frames++;
                if(flow.Finished){if(t<120 || t>121.6)throw new Exception("Timing error "+t);passed++;break;}
                if(t>1.3 && !flow.Confirmed)throw new Exception("Stalled during "+motion+" at "+t+" "+flow.Proof.Message);
            }
        }
        Yes(passed==27 && oldReject>100,"27 complete two-minute moving sequences, "+frames+" frames, "+oldReject+" outside strict acquisition");
        var cal=new Calibration{DeviceId="test-only",Aspect=16d/9,StandY=.22,StandHip=.62,SitY=.46,StandWidth=.15,SitWidth=.23};
        var still=Landmarks(cal);
        Proof ready(){
            var p=new Proof(120);for(int i=0;i<20;i++)p.Observe(i*.2,cal,still);return p;
        }
        int denied=0;
        foreach(var allow in new[]{Allow.None,Allow.Knee|Allow.Steady,Allow.Rise|Allow.Steady,Allow.Dip|Allow.Knee|Allow.Steady})
        foreach(var b in new[]{Landmarks(cal,.24,.31),Landmarks(cal,.1,.23),Landmarks(cal,knees:2),
            Landmarks(cal,conf:0),Landmarks(cal,scale:1.75),Landmarks(cal,dx:.71),Landmarks(cal,.3,0),Landmarks(cal,dh:.16)}) {
            var p=ready();p.Allow=allow;double earned=p.Seconds;
            for(int j=0;j<90;j++)p.Observe(4+j*.2,cal,b);
            // Shoulders at the standing height are enough while the arms are up or during a step. A person who sits lowers them.
            bool upright=(allow&(Allow.Dip|Allow.Rise))!=0 && b.Upper && b.Shoulder-cal.StandY<Math.Min((cal.SitY-cal.StandY)*.5,(cal.StandHip-cal.StandY)*.34) && b.Width<cal.StandWidth*1.5;
            if((p.Seconds!=earned || p.Verified) && !upright)
                throw new Exception("Invalid posture credited "+denied+" "+allow+" "+p.Message);
            denied++;
        }
        Yes(denied==32,"No credit for seated, empty, lowering hips, leaving frame, both knees bent or near camera");
        foreach(var b in new[]{Landmarks(cal,knees:1),Landmarks(cal,arm:.14),Landmarks(cal,pelvis:.13)}){
            var p=ready();double prev=p.Seconds;
            var fresh=new Proof(120);
            for(int j=0;j<50;j++){p.Observe(4+j*.2,cal,b);fresh.Observe(j*.2,cal,b);}
            Yes(!p.Verified && p.Seconds<=prev+1.06 && fresh.Seconds==0 && !fresh.Verified,"Transient evidence cannot start or maintain standing");
        }
        var gate=ready();double current=gate.Seconds;
        gate.Observe(4,cal,Landmarks(cal,arm:.02));gate.Observe(4.2,cal,still);
        Yes(gate.Verified && gate.Seconds==current,"Short lost joint freezes time, no repeat confirmation");
        gate.Observe(4.4,cal,still);
        Yes(Math.Abs(gate.Seconds-current-.2)<1e-5,"Immediately resumes on matched posture");
        gate.Watchdog(5.2);
        Yes(!gate.Verified,"No stale motion after camera stalls");
        var brief=ready();var narrow=Landmarks(cal,scale:.20);double initial=brief.Seconds;
        brief.Observe(4,cal,narrow);
        Yes(brief.Seconds==initial && !brief.Advancing,"No extrapolation from overlapping shoulder points");
        brief.Observe(4.2,cal,still);
        Yes(Math.Abs(brief.Seconds-initial-.4)<.00001,"Two clear readings repair an isolated width error");
        initial=brief.Seconds;
        brief.Observe(4.4,cal,narrow);brief.Observe(4.6,cal,narrow);brief.Observe(4.8,cal,still);
        Yes(Math.Abs(brief.Seconds-initial-.6)<.00001,"Brief shoulder overlap with four visible joints can be recovered");
        initial=brief.Seconds;
        for(int i=0;i<60;i++)brief.Observe(5+i*.2,cal,narrow);
        Yes(!brief.Verified && brief.Seconds==initial,"Sustained sideways view cannot run timer");
        foreach(var blocked in new[]{Landmarks(cal,conf:0),Landmarks(cal,.23,.24),Landmarks(cal,knees:2),Landmarks(cal,arm:.02)}){
            var negative=ready();initial=negative.Seconds;
            negative.Observe(4,cal,narrow);negative.Observe(4.2,cal,blocked);negative.Observe(4.4,cal,still);
            Yes(negative.Seconds==initial,"No interpolation through loss, confirmed sitting or occlusion");
        }
    }
}
}
#endif
