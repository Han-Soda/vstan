#if QA
using System;
using System.Collections.Generic;
using System.Linq;
namespace Vstan {
// A simple person in metres in front of a pinhole camera. No real images are used. Every standing
// movement is repeated with different heights, distances and screen angles, with a delay, noise and lost joints.
internal sealed class Dummy {
    internal struct V{public double X,Y,Z;public V(double x,double y,double z){X=x;Y=y;Z=z;}
        public static V operator+(V a,V b)=>new V(a.X+b.X,a.Y+b.Y,a.Z+b.Z);}
    internal sealed class Pose{internal V SL,SR,HL,HR,KL,KR;internal double Conf=.82;}
    readonly double height,distance,camera,tilt,fov,aspect,center;
    internal double Off,Side;              // nobody returns exactly to the calibrated place
    internal Dummy(double person,double away,double cameraHeight,double tiltDegrees,double horizontalFov,double ratio,double offset=0){
        height=person;distance=away;camera=cameraHeight;tilt=tiltDegrees*Math.PI/180;fov=horizontalFov*Math.PI/180;aspect=ratio;center=offset;
    }
    double Thigh=>.245*height;double Trunk=>.288*height;
    internal Pose Stand(double lift=0,double dx=0,double dz=0,double lean=0,double back=0,double shrug=0,double squeeze=1,double roll=0){
        double hip=.53*height+lift,z=distance+dz+Off,c=center+dx+Side;
        double a=lean*Math.PI/180;
        var pelvis=new V(c,hip,z+back);
        var neck=pelvis+new V(roll,Trunk*Math.Cos(a)+shrug,-Trunk*Math.Sin(a));
        double s=.105*height*squeeze,h=.071*height;
        return new Pose{SL=neck+new V(-s,0,0),SR=neck+new V(s,0,0),HL=pelvis+new V(-h,0,0),HR=pelvis+new V(h,0,0),
            KL=new V(c-.06*height,.285*height+Math.Max(0,lift),z),KR=new V(c+.06*height,.285*height+Math.Max(0,lift),z)};
    }
    void Knee(Pose p,bool left,double degrees,double side=0,double behind=0){
        double a=degrees*Math.PI/180;var h=left?p.HL:p.HR;
        var k=h+new V((left?-1:1)*(.01+side),-Thigh*Math.Cos(a)*(side>0?.95:1),-Thigh*Math.Sin(a)+behind);
        if(left)p.KL=k;else p.KR=k;
    }
    internal Pose Sit(){
        // At the desk, close to the camera. The pelvis is below the picture.
        double s=.105*height,h=.071*height,z=.68,y=.46+.03;
        return new Pose{SL=new V(center*.3-s,y+Trunk+.01,z),SR=new V(center*.3+s,y+Trunk+.01,z),HL=new V(center*.3-h,y,z+.08),HR=new V(center*.3+h,y,z+.08),
            KL=new V(center*.3-h,y,z-.35),KR=new V(center*.3+h,y,z-.35)};
    }
    // On a chair or a high stool at the given distance. The thighs are horizontal.
    internal Pose Chair(double seat,double away){
        double s=.105*height,h=.071*height,z=away,y=seat+.09;
        return new Pose{SL=new V(center-s,y+Trunk,z),SR=new V(center+s,y+Trunk,z),HL=new V(center-h,y,z+.05),HR=new V(center+h,y,z+.05),
            KL=new V(center-h,y-.02,z-.38),KR=new V(center+h,y-.02,z-.38)};
    }
    internal double Away=>distance;
    // t is the time inside the movement, k scales the amplitude of the person.
    internal Pose Move(Motion m,double t,int side,double k){
        double w(double period)=>(1-Math.Cos(2*Math.PI*t/period))*.5;
        double s(double period)=>Math.Sin(2*Math.PI*t/period);
        bool l=side<0;
        switch(m){
        case Motion.March:case Motion.Stride:{
            double q=s(m==Motion.March?1.67:1.5),up=(m==Motion.March?48:62)*k;
            var p=Stand(.015*q*q,.03*q,0,m==Motion.Stride?3:0,0,0,1-.05*Math.Abs(q));
            if(q>0)Knee(p,true,up*q);else Knee(p,false,-up*q);return p;}
        case Motion.SideStep:return Stand(-.02*w(2)*k,.27*k*Math.Sin(2*Math.PI*(t-1)/4));
        case Motion.Heels:return Stand(.075*k*w(3.33),0,-.02*w(3.33));
        case Motion.Rock:return Stand(.05*k*Math.Max(0,s(4))-.005,0,-.06*k*s(4));
        case Motion.Sway:return Stand(-.02*k*w(2),.13*k*s(4));
        case Motion.Shoulders:return Stand(0,0,0,0,0,.055*k*w(4),1+.03*s(4));
        case Motion.Chest:return Stand(0,0,0,-2*w(5),0,-.01*w(5),1+.06*k*w(5));
        case Motion.Reach:{var p=Stand(.01*w(6),0,0,-3*w(6),0,.085*k*w(6),1-.27*k*w(6));p.Conf=.62;return p;}
        case Motion.HipSide:{double e=w(3)*k;var p=Stand(0,(l?1:-1)*.05*e,0,0,0,0,1,(l?1:-1)*.04*e);Knee(p,l,8*e,.19*e);return p;}
        case Motion.HipBack:{double e=w(3)*k;var p=Stand(0,(l?1:-1)*.02*e,0,9*e);Knee(p,l,0,0,.17*e);return p;}
        case Motion.Balance:{double e=Math.Min(1,t/1.2);var p=Stand(0,(l?1:-1)*.06*e+.012*Math.Sin(t*3));Knee(p,l,(55+30*(k-.8))*e);return p;}
        // One leg goes back and takes the trunk with it, then the pelvis is pushed forward again.
        case Motion.HipOpen:{double e=w(5)*k;var p=Stand(-.045*k-.03*e,0,.23*k-.11*e);Knee(p,!l,28+14*e);Knee(p,l,-22);return p;}
        case Motion.Pelvic:return Stand(-.02*k*w(4)-.01,0,-.04*k*w(4),-3*w(4));
        case Motion.Hinge:{double e=w(6)*k;return Stand(-.045*e,0,0,48*e,.17*e);}
        case Motion.Breath:return Stand(0,0,0,0,0,.012*w(9));
        default:return Stand();
        }
    }
    internal Body See(Pose p,Random r=null,double loss=0){
        const int h=360;int w=(int)Math.Round(h*aspect);double size=Math.Max(w,h);
        double f=.5/Math.Tan(fov/2),cs=Math.Cos(tilt),sn=Math.Sin(tilt);
        var o=new float[51];
        // The real model sometimes puts knees that are just below the picture on its lower edge.
        bool guess=r!=null && loss>0 && r.NextDouble()<.35;
        void mark(int i,V v,double conf){
            // Positive tilt looks up, as with an open laptop.
            double y=v.Y-camera,z=v.Z*cs+y*sn,u=y*cs-v.Z*sn;
            double px=.5+f*v.X/z,py=.5-f*u/z*aspect;
            double n=r==null?0:.0045;px+=n*(r==null?0:r.NextDouble()*2-1);py+=n*(r==null?0:r.NextDouble()*2-1);
            if(px<0||px>1||py<0||py>1)conf=Math.Min(conf,.12);
            if(r!=null && r.NextDouble()<loss)conf=.15;
            if(guess && i>12 && py>1 && py<1.25){py=.95+.03*r.NextDouble();conf=.28+.1*r.NextDouble();}
            o[3*i]=(float)((py*h+(size-h)*.5)/size);o[3*i+1]=(float)((px*w+(size-w)*.5)/size);o[3*i+2]=(float)conf;
        }
        mark(5,p.SL,p.Conf);mark(6,p.SR,p.Conf);mark(11,p.HL,.8);mark(12,p.HR,.8);mark(13,p.KL,.7);mark(14,p.KR,.7);
        return Body.Read(o,w,h);
    }
    internal Calibration Calibrate(){
        var c=new Calibration{DeviceId="simulated"};var s=new Sampler();bool ok=false;
        var sit=See(Sit());for(int i=0;i<16;i++)ok=s.Add(sit,false,c);
        if(!ok)return null;
        var stand=See(Stand());ok=false;for(int i=0;i<16;i++)ok=s.Add(stand,true,c);
        return ok&&c.Valid()?c:null;
    }
    internal static List<Dummy> Rooms(){
        var all=new List<Dummy>();
        foreach(double tall in new[]{1.66,1.78,1.90})
        foreach(double away in new[]{1.35,1.7,2.15})
        foreach(var cam in new[]{(.98,12.0),(1.05,4.0),(.90,18.0),(.95,19.0),(1.25,-4.0),(1.35,-8.0)})
        foreach(double view in new[]{64.0,74.0})
            all.Add(new Dummy(tall,away,cam.Item1,cam.Item2,view,16d/9,all.Count%3*.12-.12));
        return all.Where(d=>{var c=d.Calibrate();if(c==null)return false;
            // The person has to be recognised at the place of the break, otherwise the movement cannot start at all.
            foreach(double o in new[]{0,.15,-.1}){d.Off=o;bool seen=c.Classify(d.See(d.Stand()))=="";d.Off=0;if(!seen)return false;}
            return true;}).ToList();
    }
}
internal sealed partial class Shell {
    static void CheckBodies(){
        var rooms=Dummy.Rooms();
        Yes(rooms.Count>=24,"Simulated rooms with a valid calibration: "+rooms.Count);
        var moves=Library.All.Where(e=>!e.Timer).ToList();
        var bad=new List<string>();int runs=0,frames=0,strict=0;
        var reasons=new Dictionary<string,int>();var where=new Dictionary<string,string>();
        foreach(var ex in moves){
            int stops=0,total=0;double slow=0;
            for(int i=0;i<rooms.Count;i++)for(int style=0;style<5;style++){
                var r=new Random(i*31+style*7+ex.Id.Length);var room=rooms[i];room.Off=room.Side=0;var c=room.Calibrate();
                room.Off=new[]{0,0,.05,.15,-.1}[style];room.Side=new[]{0,.05,0,-.06,.04}[style];
                var s=new Session();s.Blocks.Add(Block.Standing(Library.Get("march"),6));s.Blocks.Add(Block.Standing(ex,ex.Seconds));s.Blocks.Add(Block.Calm(6));
                var f=new Flow(s);double t=0,since=0;double delay=.25+.4*r.NextDouble(),k=new[]{.75,1.0,1.2,1.0,1.1}[style];
                Exercise current=null;int part=-1;bool begun=false,wasOk=false;
                while(!f.Finished && t<200){
                    if(f.Now.Ex!=current||f.Piece!=part){current=f.Now.Ex;part=f.Piece;since=t;}
                    double inside=Math.Max(0,t-since-delay);
                    var pose=!begun?room.Stand():room.Move(current.Motion,inside,f.Step.Side,k);
                    var body=room.See(pose,r,begun?.02:0);
                    if(c.Classify(body)!="")strict++;
                    f.Observe(t,c,body);frames++;
                    bool ok=f.Finished||f.Confirmed;
                    if(ok)begun=true;
                    if(begun && wasOk && !ok){stops++;string why=ex.Id+" / during "+f.Now.Ex.Id+" / "+f.Proof?.Message;reasons[why]=reasons.TryGetValue(why,out int q)?q+1:1;where[why]=$"room {i} k={k} in={f.BlockIn:F1} dy={body.Shoulder-c.StandY:F3} dh={body.Hip-c.StandHip:F3} w={body.Width/c.StandWidth:F2} h={body.Height/(c.StandHip-c.StandY):F2} U{body.Upper} P{body.Pelvis} F{body.Folded} gap={c.SitY-c.StandY:F2} trunk={c.StandHip-c.StandY:F2} hip={c.StandHip:F2}";}
                    wasOk=ok;t+=.17+.05*r.NextDouble();
                }
                total++;runs++;slow+=t/(s.Seconds+.95);
                if(!f.Finished)bad.Add(ex.Id+" never finished in room "+i);
            }
            Console.WriteLine($"  {ex.Id,-10} runs {total}  false stops {stops}  duration x{slow/total:F3}");
            if(stops>0)bad.Add(ex.Id+" stops "+stops);
        }
        foreach(var v in reasons.OrderByDescending(v=>v.Value).Take(40))Console.WriteLine($"  {v.Value,4}  {v.Key}   {where[v.Key]}");
        foreach(var b in bad.Take(24))Console.WriteLine("  ! "+b);
        Yes(bad.Count==0,$"No false stops in {runs} simulated sessions, {frames} frames, {strict} of them outside the strict standing pose");

        // The pelvis at the very edge of the picture: the setup accepts it, and a step back moves it outside.
        {
            var r=new Random(11);var step=Library.Get("hipopen");int found=0,runs2=0;
            for(int tried=0;found<30 && tried<30000;tried++){
                var room=new Dummy(1.6+.35*r.NextDouble(),1.3+1.2*r.NextDouble(),.85+.3*r.NextDouble(),14+10*r.NextDouble(),60+18*r.NextDouble(),16d/9,.3*r.NextDouble()-.15);
                var c=room.Calibrate();if(c==null || c.StandHip<.945)continue;
                found++;
                foreach(double off in new[]{0,.08,.15})foreach(double k in new[]{.75,1.0}){
                    room.Off=off;if(c.Classify(room.See(room.Stand()))!="")continue;
                    var s=new Session();s.Blocks.Add(Block.Standing(Library.Get("march"),4));s.Blocks.Add(Block.Standing(step,step.Seconds));
                    var f=new Flow(s);double t=0,since=0;Block now=null;int part=-1;bool begun=false,was=false;
                    while(!f.Finished && t<90){
                        if(f.Now!=now||f.Piece!=part){now=f.Now;part=f.Piece;since=t;}
                        f.Observe(t,c,room.See(!begun?room.Stand():room.Move(now.Ex.Motion,Math.Max(0,t-since-.4),f.Step.Side,k),r));
                        bool ok=f.Finished||f.Confirmed;begun|=ok;
                        if(was&&!ok)throw new Exception($"A step back stops at the edge of the picture: hip {c.StandHip:F3}, {off*100:F0} cm, {f.Proof?.Message}");
                        was=ok;t+=.2;
                    }
                    runs2++;
                }
            }
            Yes(found==30 && runs2>120,"A step back at the lower edge of the picture: "+runs2+" sessions without a stop");
        }

        // The person comes up to the computer, for example to use the mouse, and goes back.
        {
            int walks=0,jumps=0;
            foreach(var id in new[]{"march","hipback","hinge"})for(int i=0;i<rooms.Count;i++)foreach(bool swap in new[]{false,true}){
                var room=rooms[i];room.Off=room.Side=0;var c=room.Calibrate();var ex=Library.Get(id);var r=new Random(i);double t=0;
                var s=new Session();s.Blocks.Add(Block.Standing(ex,40));s.Blocks.Add(Block.Calm(20));var f=new Flow(s);
                for(;t<9;t+=.2)f.Observe(t,c,room.See(t<1.4?room.Stand():room.Move(ex.Motion,t-1.4,f.Step.Side,1),r));
                double most=f.Earned,lost=0;int index=0;
                for(double q=0;q<16;q+=.2,t+=.2){
                    if(swap && index==0 && q>4.5){f.Swap();index=f.Index;most=f.Earned;}
                    double near=(room.Away-.6)*Math.Max(0,Math.Min(1,q<9?q/1.1:(10.1-q)/1.1));f.Observe(t,c,room.See(room.Stand(0,.03*Math.Sin(q*4),-near),r));
                    most=Math.Max(most,f.Earned);lost=Math.Max(lost,most-f.Earned);
                    if(swap && index>0 && (f.Index<index || f.Now.Ex==ex))throw new Exception("A replaced movement comes back: "+id+" room "+i);
                }
                if(swap)continue;walks++;if(lost>1.2)jumps++;
            }
            Yes(jumps*20<walks,$"Coming up to the computer: the clock steps back in {jumps} of {walks} cases, a replaced movement does not come back");
        }

        // The same rooms, but the person sits down, leaves, crouches or stays bent in the middle of a movement.
        int checks=0;double worst=0;foreach(var q in rooms)q.Off=q.Side=0;
        foreach(var ex in moves)for(int i=0;i<rooms.Count;i++)foreach(int what in new[]{0,1,2,3,4,5,6,7}){
            var room=rooms[i];var c=room.Calibrate();var r=new Random(i+what);
            var s=new Session();s.Blocks.Add(Block.Standing(ex,ex.Seconds));var f=new Flow(s);double t=0;
            while(f.Earned<ex.Seconds*.4 && t<60){f.Observe(t,c,room.See(t<1.4?room.Stand():room.Move(ex.Motion,t-1.2,f.Step.Side,1),r));t+=.2;}
            // Back to the upright position first, so the provisional part is settled.
            for(int q=0;q<6;q++){f.Observe(t,c,room.See(room.Stand(),r));t+=.2;}
            double had=f.Earned;
            for(int q=0;q<120;q++){
                // 4: an office chair behind the standing place, 5: a chair at the standing place, 6 and 7: a high chair farther and a low one closer
                var p=what==0?room.Sit():what==1?room.Stand(0,3.5):what==2?room.Stand(-.48,0,.1,18):what==3?room.Stand(-.05,0,0,62,.2):
                    what==6?room.Chair(.53,room.Away+.3):what==7?room.Chair(.42,room.Away-.3):room.Chair(.47,room.Away+(what==4?.55:0));
                f.Observe(t,c,room.See(p,r,.001));t+=.2;
            }
            worst=Math.Max(worst,f.Earned-had);checks++;
            if(f.Finished || f.Earned>had+.25)throw new Exception($"Credit while not standing: {ex.Id} room {i} case {what} +{f.Earned-had:F2}");
        }
        Yes(true,$"No credit for sitting, leaving, crouching or staying bent: {checks} cases, at most {worst:F2} s");

        // A bend is accepted only after the person has straightened up.
        {
            var room=rooms[0];var c=room.Calibrate();var p=new Proof(60){Allow=Allow.Dip,Barrier=60};double t=0;
            for(int q=0;q<12;q++){p.Observe(t,c,room.See(room.Stand()));t+=.2;}
            double had=p.Seconds;for(int q=0;q<12;q++){p.Observe(t,c,room.See(room.Stand(-.05,0,0,55,.2)));t+=.2;}
            Yes(p.Verified && p.Seconds>had+2 ,"Time continues during a short bend");
            var copy=p.Seconds;p.Observe(t,c,room.See(room.Stand()));
            Yes(p.Seconds>copy,"A bend is confirmed by standing up");
            had=p.Seconds;for(int q=0;q<40;q++){t+=.2;p.Observe(t,c,room.See(room.Sit()));}
            Yes(p.Seconds<=had+.01 && !p.Verified,"Sitting down after a bend returns the provisional seconds");
        }
    }
}
}
#endif
