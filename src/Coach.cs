using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using static Vstan.Ui;
using static System.Math;
namespace Vstan {

// Articulated in local coordinates. The feet are the fixed reference for the legs.
// The example can turn slightly to expose a heel or shoulder; the user faces the camera.
// Side views and floor positions live in CoachSide.cs.
internal sealed partial class Coach : FrameworkElement {
    internal const int W0=480,H0=444;
    const string skin="#F5AE80",shadow="#CC795C",hair="#17263E",ink="#23334F",
        top="#C7F58A",sleeve="#A7DF79",sock="#F6FAFF",trousers="#899BFF",far="#536FBE",idle="#819DBB";
    DrawingContext c;
    Motion move;
    double seconds,extent=-1;
    bool lastWalk;
    int side;                    // -1 is the left side of the person repeating the movement
    bool back;                   // the body returns to the starting position
    internal bool Plain;         // small pictures without the ground line and rings
    static readonly Dictionary<string,Geometry> shapes=new Dictionary<string,Geometry>();
    static readonly Dictionary<string,Pen> pens=new Dictionary<string,Pen>();
    public Coach(){
        Width=W0;Height=H0;IsHitTestVisible=false;UseLayoutRounding=false;SnapsToDevicePixels=false;
    }
    // An extent of -1 lets the movement follow its own rhythm. Floor positions receive it from the session.
    public void Show(Motion m,double t,bool slow=false,int which=0,double amount=-1,bool returning=false){
        if(m==move && Abs(seconds-t)<.001 && slow==lastWalk && which==side && Abs(amount-extent)<.0005 && returning==back)return;
        move=m;seconds=t;lastWalk=slow;side=which;extent=amount;back=returning;InvalidateVisual();
    }
    static Point P(double x,double y)=>new Point(x,y);
    static Point Between(Point a,Point b,double t)=>a+(b-a)*t;
    static double Sq(double x)=>x*x;
    static double Mix(double a,double b,double t)=>a+(b-a)*t;
    internal static double Ease(double x){x=Max(0,Min(1,x));return x*x*(3-2*x);}
    // One repetition: out, hold, back, rest.
    static double Pulse(double t,double period,double rise,double hold,double fall){
        double u=(t%period+period)%period;
        return u<rise+hold?Ease(u/rise):1-Ease((u-rise-hold)/fall);
    }
    static Vector Down(double degrees)=>new Vector(Sin(degrees*PI/180),Cos(degrees*PI/180));
    static Vector Up(double degrees)=>new Vector(Sin(degrees*PI/180),-Cos(degrees*PI/180));
    // Two-bone joint. A bulge of 1 bends it to the left of the direction a -> b.
    static Point Bend(Point a,Point b,double la,double lb,double bulge){
        var v=b-a;double d=Max(1,Min(la+lb-.01,v.Length));
        if(v.Length<.01)v=new Vector(0,1);
        v.Normalize();
        double x=(la*la-lb*lb+d*d)/(2*d),h=Sqrt(Max(0,la*la-x*x));
        return a+v*x+new Vector(-v.Y,v.X)*h*bulge;
    }
    static Pen Stroke(string color,double w){
        string key=color+w;
        if(!pens.TryGetValue(key,out Pen pn)){
            pn=new Pen(B(color),w){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round,LineJoin=PenLineJoin.Round};
            pn.Freeze();pens[key]=pn;
        }
        return pn;
    }
    void Spot(string color,Point p,double rx,double ry=-1)=>c.DrawEllipse(B(color),null,p,rx,ry<0?rx:ry);
    void Edge(string color,double width,Point a,Point b)=>c.DrawLine(Stroke(color,width),a,b);
    void Shape(string color,string data){
        if(!shapes.TryGetValue(data,out Geometry g)){
            g=Geometry.Parse(data);g.Freeze();shapes[data]=g;
        }
        c.DrawGeometry(B(color),null,g);
    }
    void Area(string color,params Point[] pts){
        var g=new StreamGeometry();using(var q=g.Open()){
            q.BeginFigure(pts[0],true,true);
            for(int i=1;i<pts.Length;i++)q.LineTo(pts[i],true,false);
        } g.Freeze();c.DrawGeometry(B(color),null,g);
    }
    void Limb(string color,Point a,double ra,Point b,double rb){
        var v=b-a;var length=v.Length;
        if(length>.01){
            Vector n=new Vector(-v.Y/length,v.X/length);
            Area(color,a+n*ra,a-n*ra,b-n*rb,b+n*rb);
        }
        Spot(color,a,ra);Spot(color,b,rb);
    }
    void Arrow(Point a,Point b,double size,string color){
        var v=b-a; if(v.Length<.001)return;
        v.Normalize();var n=new Vector(-v.Y,v.X);
        Edge(color,3.8,a,b);Edge(color,3.8,b,b-v*size+n*(size*.77));Edge(color,3.8,b,b-v*size-n*(size*.77));
    }
    void Dashes(string color,double w,Point a,Point b,double on=8,double off=9){
        var v=b-a;double n=v.Length;if(n<1)return;
        v.Normalize();
        for(double x=0;x<n;x+=on+off)Edge(color,w,a+v*x,a+v*Min(n,x+on));
    }
    void Arc(string color,double w,Point o,double r,double from,double to,bool arrow=true){
        Point at(double g)=>o+new Vector(r*Cos(g*PI/180),r*Sin(g*PI/180));
        int n=Max(6,(int)(Abs(to-from)/7));
        for(int i=0;i<n;i++)Edge(color,w,at(from+(to-from)*i/n),at(from+(to-from)*(i+1)/n));
        if(!arrow)return;
        var tip=at(to);var v=tip-at(to-Sign(to-from)*12);v.Normalize();var q=new Vector(-v.Y,v.X);
        Edge(color,w,tip,tip-v*10+q*8);Edge(color,w,tip,tip-v*10-q*8);
    }
    void Backdrop(bool ground=true){
        if(Plain)return;
        Spot("#1C3350",P(240,219),198,198);
        Spot("#223D5D",P(240,219),166,166);
        if(!ground)return;
        Spot("#16263D",P(241,405),159,13);
        Edge("#577595",1.6,P(54,402),P(426,402));
        if(move==Motion.Ready){
            for(int n=-1;n<=1;n+=2)for(int k=-1;k<=1;k+=2){
                var corner=P(240+n*109,174+k*99);
                Edge(top,4,corner,corner+new Vector(-n*26,0));Edge(top,4,corner,corner+new Vector(0,-k*26));
            }
        }
    }
    void Head(double x,double y,double yaw,double lean){
        c.PushTransform(new TranslateTransform(x,y));
        c.PushTransform(new RotateTransform(lean));
        Spot(skin,P(0,0),21,25);
        Shape(skin,"M-15,-10 Q4,-27 19,-10 L19,3 Q23,26 10,26 Q-3,26 -12,13Z");
        if(yaw>.25)Shape(skin,"M18,-2 L24,7 Q25,9 18,9Z");
        else Shape("#E48D66","M3,0 L6,6 Q7,8 3,8Z");
        Shape(hair,"M-19,13 C-24,8 -28,-6 -23,-15 Q-22,-22 -14,-22 C-12,-29 -3,-32 6,-29 Q20,-31 25,-21 C30,-12 17,-10 9,-11 Q0,-11 -3,-15 Q-6,-7 -11,-7 L-14,6Z");
        Shape("#324974","M-19,-20 Q-8,-34 7,-26 Q-12,-25 -19,-16Z");
        double ear=-20+9*yaw;
        Spot(skin,P(ear,6),4.6,6.2);Spot("#E38C66",P(ear-1,6),1.9,3);
        double eye=8+8*yaw;
        Spot(hair,P(eye,1),1.8,2.4);
        Edge(hair,1.9,P(eye-3,-4.8),P(eye+1,-5.5));
        if(yaw<.63){
            Spot(hair,P(eye-15,1),1.8,2.4);
            Edge(hair,1.9,P(eye-18,-5),P(eye-13,-5));
        }
        double mouth=2+yaw*11;
        Edge("#A55649",1.65,P(mouth-4,14),P(mouth+1,14.4));Edge("#A55649",1.65,P(mouth+1,14.4),P(mouth+4,12.7));
        c.Pop();c.Pop();
    }

    struct Leg {
        public Point H,K,A,Toe,Foot;
        public double Angle,Length;
        public bool Front;
    }
    Leg Solve(int side,double hipX,double hipY,double lat,double forward,double heel,double lift){
        bool near=side<0;
        var h=P(hipX+side*19*lat,hipY);
        double width=move==Motion.Sway?48:32;
        var foot=P(240+side*width*lat,402-side*forward*7-lift*24);
        double k=move==Motion.Sway?side*.47:1.0;
        double scale=move==Motion.Sway?k:(forward>.4?1:.69);
        double len=scale*28,theta=.53*heel+.065*lift;
        var pivot=P(foot.X+len,foot.Y-3);
        var a=P(pivot.X-len*Cos(theta)+16*Sin(theta),pivot.Y-len*Sin(theta)-16*Cos(theta));
        var mid=Between(h,a,.505);
        // Equal-length two-link leg solved in the plane of knee flexion.
        double rest=383-side*forward*7-225;
        double flex=Sqrt(Max(4,(Sq(rest)+Sq((width-19)*lat)+18-(a-h).LengthSquared)*.25));
        var knee=mid+new Vector(flex*forward,0);
        return new Leg{H=h,K=knee,A=a,Toe=pivot,Foot=foot,Angle=theta,Length=scale,Front=near};
    }
    void DrawLeg(Leg v){
        bool n=v.Front;
        var dark=n?"#667ADA":"#425FA4";
        var cloth=n?trousers:far;
        var h=v.H;var k=v.K;var a=v.A;
        Limb(n?sock:"#BDCFEB",Between(k,a,.59),9,a+new Vector(0,7),8.6);
        Limb(cloth,h,20.7,k,15.2);
        var shank=Between(k,a,.31);
        Limb(cloth,k,15.3,shank,15.9);
        var cuff=Between(k,a,.79);
        Limb(cloth,shank,15.9,cuff,11);
        Edge(dark,5,cuff+new Vector(-10,1),cuff+new Vector(10,1));
        if(n){
            Edge("#A8B5FF",2.5,Between(h,k,.25)+new Vector(-15,0),Between(h,k,.83)+new Vector(-12,0));
            Edge("#A8B5FF",2.4,Between(k,a,.06)+new Vector(-12,0),Between(k,a,.59)+new Vector(-10,0));
        }
        // Heel rotates around the ball of the foot. The toe stays in contact.
        double size=Abs(v.Length);
        double sign=Sign(v.Length);
        var pivot=v.Toe;
        c.PushTransform(new RotateTransform(v.Angle*180/PI,pivot.X,pivot.Y));
        c.PushTransform(new TranslateTransform(v.Foot.X,v.Foot.Y));
        c.PushTransform(new ScaleTransform(sign,1));
        double end=28*size;
        Area(n?sock:"#BBCDEA",P(-11,-17),P(8,-18),P(end,-9),P(end,-1),P(-12,-1));
        Spot(n?sock:"#BBCDEA",P(-2,-11),11,9);
        Edge(n?"#B0C7EF":"#89A6D8",5,P(-11,-6),P(-11,-14));
        Edge(n?"#465D9E":"#344C80",4.4,P(-11,-2),P(end,-2));
        if(size>.6){
            Edge("#93A9CE",2.4,P(8,-13),P(13,-15));Edge("#93A9CE",2.4,P(14,-10),P(19,-12));
        }
        c.Pop();c.Pop();c.Pop();
        Spot(n?sock:"#BBCDEA",pivot+new Vector(sign*1,-3.3),9,5.4);
        Edge(n?"#465D9E":"#344C80",4.4,pivot+new Vector(-1*sign,1),pivot+new Vector(7*sign,1));
    }
    void Torso(double center,double y,double lat,double advance,double up){
        double w=.74+.26*lat;
        // Shirt collar stays on the neck as the arm sockets roll.
        c.PushTransform(new TranslateTransform(center,y));
        c.PushTransform(new ScaleTransform(w,1));
        Shape("#6C80DF","M-39,97 Q0,88 39,99 L39,120 Q28,131 0,130 Q-37,133 -39,121Z");
        Shape(top,"M-36,4 Q-25,-8 -12,-9 L13,-9 Q32,-6 38,5 Q45,24 37,55 Q33,79 40,104 Q-5,115 -40,106 Q-34,73 -40,45 Q-46,16 -36,4Z");
        Shape("#ABE17C","M-37,9 Q-13,41 -23,67 Q-29,87 -8,109 L-40,106 Q-36,69 -41,41Z");
        Shape("#B3E579","M39,97 Q9,106 -39,98 L-40,106 Q-1,115 40,104Z");
        Shape("#93C66B","M-15,-9 Q-14,4 1,4 Q17,5 19,-7 L13,-10Z");
        Shape(skin,"M-11,-9 Q-4,2 9,-4 L14,-10 L10,-28 L-10,-24Z");
        Shape("#D08262","M-10,-20 L12,-15 L11,-23 L-10,-26Z");
        c.Pop();c.Pop();
        double sh=34*lat;
        foreach(int s in new[]{-1,1})
            Limb(s<0?sleeve:top,P(center+s*sh*.57,y+10),13,P(center+s*sh+advance,y+9-up),15.5);
    }
    void Arm(double x,double y,int sign,double phase,double lateral,double forward){
        bool near=sign<0;
        string arm=near?skin:shadow;
        // Contralateral arm swing. The elbow keeps a small bend throughout.
        var shoulder=P(x,y);
        double yaw=move==Motion.March?-.40*phase*sign:0;
        double outward=(move==Motion.Sway?.28:.168)*sign*lateral;
        var elbow=shoulder+new Vector(59*(Sin(yaw-.11)*forward+outward),59*Cos(yaw-.11)*Cos(outward));
        var wrist=elbow+new Vector(50*(Sin(yaw+.24)*forward+outward*.46),50*Cos(yaw+.24));
        var palm=wrist+new Vector(forward*(3+11*yaw),9);
        Limb(arm,shoulder,11.8,elbow,9.3);
        Limb(arm,elbow,9.6,wrist,6.2);
        Limb(arm,wrist,6.3,palm,7.6);
        Limb(arm,palm,7.6,palm+new Vector(1,7),6);
        Edge(near?"#E79B73":"#BA725A",3,palm+new Vector(4,-4),palm+new Vector(6.7,3));
        if(near){
            var band=Between(elbow,wrist,.85);
            Edge(ink,7,band+new Vector(-5,-1),band+new Vector(5,1));
            Spot("#4E6588",band+new Vector(-2,0),3.7);
        }
        var end=Between(shoulder,elbow,.445);
        Limb(near?top:"#9DCD6B",shoulder,15.4,end,13.8);
        var v=elbow-shoulder;v.Normalize();var perp=new Vector(-v.Y,v.X);
        var cuff=end+v*5.7;
        Edge(near?sleeve:"#8EC265",4.5,cuff+perp*12,cuff-perp*12);
    }

    // Limbs between joints that the caller chooses. Same proportions and clothing as in Arm and DrawLeg.
    void FreeArm(Point s,Point e,Point w,bool near,Vector? point=null,bool lit=false){
        string arm=near?skin:shadow;
        var f=w-e;if(f.Length<.5)f=new Vector(0,1);
        f.Normalize();
        var fingers=point??f;fingers.Normalize();
        var palm=w+f*3+fingers*6;var tip=palm+fingers*7;
        Limb(arm,s,11.8,e,9.3);Limb(arm,e,9.6,w,6.2);
        Limb(arm,w,6.3,palm,7.6);Limb(arm,palm,7.6,tip,6);
        var u=e-s;if(u.Length<.5)u=new Vector(0,1);
        double length=u.Length;u.Normalize();
        if(near){
            var band=Between(e,w,.82);var across=new Vector(-f.Y,f.X);
            Edge(ink,7,band-across*5,band+across*5);Spot("#4E6588",band,3.5);
        }
        var end=s+u*Min(26.3,length*.6);var q=new Vector(-u.Y,u.X);
        Limb(near?top:lit?"#B9EB81":"#9DCD6B",s,15.4,end,13.8);
        var cuff=end+u*Min(5.7,length*.12);
        Edge(near||lit?sleeve:"#8EC265",4.5,cuff+q*12,cuff-q*12);
    }
    void FreeLeg(Point h,Point k,Point a,double turn,double size,bool n){
        string dark=n?"#667ADA":"#425FA4",cloth=n?trousers:far;
        var t=k-h;if(t.Length<.5)t=new Vector(0,1);
        t.Normalize();
        var s=a-k;if(s.Length<.5)s=new Vector(0,1);
        s.Normalize();
        var ta=new Vector(-t.Y,t.X);var sa=new Vector(-s.Y,s.X);
        Limb(n?sock:"#BDCFEB",Between(k,a,.59),9,a+s*7,8.6);
        Limb(cloth,h,20.7,k,15.2);
        var calf=Between(k,a,.31);
        Limb(cloth,k,15.3,calf,15.9);
        var cuff=Between(k,a,.79);
        Limb(cloth,calf,15.9,cuff,11);
        Edge(dark,5,cuff-sa*10,cuff+sa*10);
        if(n){
            // The highlight stops before the crease of a bent knee.
            double fold=Min(1,Abs(Vector.AngleBetween(t,s))/80);
            Edge("#A8B5FF",2.5,Between(h,k,.25)+ta*15,Between(h,k,.83-.3*fold)+ta*12);
            Edge("#A8B5FF",2.4,Between(k,a,.06+.3*fold)+sa*12,Between(k,a,.59)+sa*10);
        }
        Shoe(a,turn,size,n);
    }
    // Drawn from the ankle. A negative size mirrors the toe, the turn is clockwise.
    void Shoe(Point ankle,double turn,double size,bool n){
        double s=Abs(size),end=28*s;
        string body=n?sock:"#BBCDEA";
        c.PushTransform(new TranslateTransform(ankle.X,ankle.Y));
        c.PushTransform(new RotateTransform(turn));
        c.PushTransform(new ScaleTransform(size<0?-1:1,1));
        c.PushTransform(new TranslateTransform(0,19));
        Area(body,P(-11,-17),P(8,-18),P(end,-9),P(end,-1),P(-12,-1));
        Spot(body,P(-2,-11),11,9);
        Spot(body,P(end+1,-6.3),9*Min(1,s+.25),5.4);
        Edge(n?"#B0C7EF":"#89A6D8",5,P(-11,-6),P(-11,-14));
        Edge(n?"#465D9E":"#344C80",4.4,P(-11,-2),P(end+6*Min(1,s+.2),-2));
        if(s>.6){
            Edge("#93A9CE",2.4,P(8,-13),P(13,-15));Edge("#93A9CE",2.4,P(14,-10),P(19,-12));
        }
        c.Pop();c.Pop();c.Pop();c.Pop();
    }

    void HeelDetail(Leg leg,double heel){
        var center=P(380,298);
        Edge("#769BB5",1.9,leg.Toe+new Vector(8,6),center);
        var clip=new EllipseGeometry(center,77,77);
        c.DrawGeometry(B("#13273D"),Stroke("#7CA7CA",2),clip);
        c.PushClip(clip);
        c.PushTransform(new TranslateTransform(center.X,center.Y+38));
        c.PushTransform(new ScaleTransform(1.86,1.86));
        c.PushTransform(new TranslateTransform(-leg.Foot.X-7,-leg.Foot.Y));
        Edge("#7294AC",1.5,leg.Foot-new Vector(60,-1),leg.Foot+new Vector(70,1));
        DrawLeg(leg);
        Edge(top,2.1,leg.Toe+new Vector(-7,6),leg.Toe+new Vector(8,6));
        c.Pop();c.Pop();c.Pop();c.Pop();
        Arrow(P(334,321),P(334,298-heel*22),7.4,top);
    }
    void Cues(double march,double heel,double roll,double sway,Point socket,Leg left,Leg right){
        switch(move){
        case Motion.March:
        case Motion.Stride:
            // Remain in place: the short vertical pulse follows the lifted shoe.
            foreach(int s in new[]{-1,1}){
                double w=Math.Max(0,march*s);
                double x=240+96*s, y=373-w*15;
                Arrow(P(x,y+14),P(x,y-14),8,w>.16?top:idle);
            }break;
        case Motion.Heels:
            Arrow(P(127,369),P(127,328-heel*16),10,top);
            if(Plain)break;
            right.Front=true;
            HeelDetail(right,heel);
            break;
        case Motion.Shoulders:{
            // In screen coordinates the coach faces right: up -> back -> down.
            var origin=P(122,130);
            Point ring(double ang)=>origin+new Vector(34*Cos(ang),-34*Sin(ang));
            for(int i=0;i<34;i++)Edge("#96B4CF",3.4,ring(.21+i*.133),ring(.21+(i+1)*.133));
            Arrow(ring(4.50),ring(4.89),9,top);
            Spot(top,ring(roll-PI/2),6);
            c.DrawEllipse(null,Stroke("#F5FFD9",2.5),socket,20,20);
            Spot("#F5FFD9",socket,3.4);
            break;}
        case Motion.Sway:
            foreach(int s in new[]{-1,1}){
                double x=240+103*s;
                Arrow(P(x-12*s+sway*9,221),P(x+32*s+sway*9,221),11,s*sway>-.1?top:idle);
                Edge(s*sway>-.1?top:"#607FA5",4,P(240+50*s-21,411),P(240+50*s+21,411));
            }break;
        }
    }
    protected override void OnRender(DrawingContext dc){
        c=dc;
        switch(move){
            case Motion.Ready:case Motion.March:case Motion.Stride:case Motion.Heels:case Motion.Shoulders:case Motion.Sway:Classic();break;
            case Motion.SideStep:case Motion.Chest:case Motion.Reach:case Motion.HipSide:case Motion.Balance:case Motion.Breath:Facing();break;
            default:Profile();break;
        }
        c=null;
    }
    void Classic(){
        bool stride=move==Motion.Stride;
        double t=seconds,phase=t*2*PI/(stride?1.5:lastWalk?2.0:5d/3);
        double march=move==Motion.March||stride?Sin(phase):0;
        double sway=move==Motion.Sway?Sin(t*2*PI/4):0;
        double heel=move==Motion.Heels?(1-Cos(t*2*PI/(10d/3)))*.5:0;
        double roll=move==Motion.Shoulders?t*2*PI/4:0;
        double lat=move==Motion.Sway?1:move==Motion.Ready?.96:.84;
        double fwd=Sqrt(1-lat*lat);
        double shX=7.6*Sin(roll),shLift=6.9*(1-Cos(roll));
        double dx=24*sway-5*march+12*heel,mid=240+dx,hipY=225-11.9*heel-2.6*Sq(march)+6.1*Sq(sway);
        double y=hipY-119-.65*Sin(2.2*t);
        double upper=mid+fwd*3;
        var left=Solve(-1,mid,hipY,lat,fwd,heel,Pow(Max(0,-march),1.6));
        var right=Solve(1,mid,hipY,lat,fwd,heel,Pow(Max(0,march),1.6));
        Backdrop();
        if(!Plain){
            Spot("#101F37",P(left.Foot.X+7,407),39-10*Max(0,-march),5);
            Spot("#101F37",P(right.Foot.X+7,399),39-10*Max(0,march),4);
        }
        if(stride)Swing(P(upper+34*lat,y+9),-march,false);
        else Arm(upper+34*lat+shX,y+9-shLift,1,march,lat,fwd);
        DrawLeg(right);DrawLeg(left);
        Torso(upper,y,lat,shX,shLift);
        Head(upper+4*fwd,y-34,fwd,1.3*march);
        var socket=P(upper-34*lat+shX,y+9-shLift);
        if(stride)Swing(socket,march,true);
        else Arm(socket.X,socket.Y,-1,march,lat,fwd);
        Cues(march,heel,roll,sway,socket,left,right);
    }
    // Bent elbows, the hand travels between the hip and the chest.
    void Swing(Point shoulder,double phase,bool near){
        double a=2+32*phase,b=a+82+12*phase;
        var elbow=shoulder+new Vector(59*Sin(a*PI/180)*.86-4,59*Cos(a*PI/180));
        var wrist=elbow+new Vector(50*Sin(b*PI/180)*.8,50*Cos(b*PI/180));
        FreeArm(shoulder,elbow,wrist,near);
    }

    // Front view. Mirrored for the viewer: screen left is their left side.
    void Facing(){
        double t=seconds,lat=.94,fwd=Sqrt(1-lat*lat);
        double x=240,hipY=225,up=0,tilt=0,wide=1,scale=1,beat=0;
        double lf=-18,rf=18,ll=0,rl=0;          // feet and lifts
        int which=side==0?-1:side;
        switch(move){
        case Motion.SideStep:{
            double u=(t%4+4)%4;
            double go(double at)=>Ease(u-at);
            double hop(double at)=>u>at&&u<at+1?Sin((u-at)*PI):0;
            rf=-13+58*(go(0)-go(3));lf=-45+58*(go(1)-go(2));
            rl=hop(0)+hop(3);ll=hop(1)+hop(2);
            beat=Ease((rf-lf-32)/55);x=240+(lf+rf)*.5;hipY+=5*beat;
            break;}
        case Motion.Chest:beat=Pulse(t,5,1.5,1.2,1.7);wide=1+.03*beat;up=-2*beat;break;
        case Motion.Reach:beat=Pulse(t,6,2.4,.7,2.6);up=6*beat;scale=.865;break;
        case Motion.HipSide:beat=Pulse(t,3,1.05,.3,1.2);x=240-which*9*Ease(beat*2);lf=-16;rf=16;break;
        case Motion.Balance:beat=Ease(t/1.1);x=240-which*10*beat+Sin(t*1.7)*1.3;tilt=Sin(t*1.7)*.7;break;
        case Motion.Breath:{
            double u=(t%9+9)%9;beat=u<4?Ease(u/4):1-Ease((u-4)/5);
            up=3.2*beat;wide=1+.035*beat;break;}
        }
        Backdrop();
        if(scale!=1)c.PushTransform(new ScaleTransform(scale,scale,240,402));
        if(move==Motion.Breath && !Plain){
            double r=128+54*beat;
            c.DrawEllipse(null,Stroke("#5E7F9F",2.2),P(240,214),182,182);
            c.DrawEllipse(B("#2A4866"),Stroke(top,3.6),P(240,214),r,r);
        }
        double y=hipY-119-.6*Sin(2.2*t),upper=x+fwd*2;
        Point sl=P(upper-34*lat*wide,y+9-up),sr=P(upper+34*lat*wide,y+9-up);
        Point hl=P(x-19*lat,hipY),hr=P(x+19*lat,hipY);
        Point al=P(240+lf,383-ll*11),ar=P(240+rf,383-rl*11);
        // A knee bends towards the viewer, only a part of it is seen from the front.
        Point soft(Point h,Point a,double g){var m=Between(h,a,.503);return m+(Bend(h,a,80,79,g)-m)*.42;}
        double tl=0,tr=0;Point kl=soft(hl,al,1),kr=soft(hr,ar,-1);
        if(move==Motion.HipSide || move==Motion.Balance){
            bool l=which<0;var hip=l?hl:hr;int g=l?-1:1;
            Point k,a;double turn;
            if(move==Motion.HipSide){
                double w=3+23*beat;
                k=hip+new Vector(g*80*Sin(w*PI/180),80*Cos(w*PI/180));
                a=hip+new Vector(g*158*Sin(w*PI/180),158*Cos(w*PI/180));turn=-g*w*.9;
            }else{
                // The raised knee points at the viewer, so the thigh looks shorter.
                k=hip+new Vector(g*(2+11*beat),80-23*beat);a=k+new Vector(-g*4*beat,79-10*beat);turn=g*12*beat;
            }
            if(l){kl=k;al=a;tl=turn;}else{kr=k;ar=a;tr=turn;}
        }
        if(!Plain){
            Spot("#101F37",P(al.X-6,407),30-10*Min(1,(383-al.Y)/20),4.4);
            Spot("#101F37",P(ar.X+6,406),30-10*Min(1,(383-ar.Y)/20),4.2);
        }
        Point el,wl,er,wr;Vector? pl=null,pr=null;bool over=false;
        Point arm(Point s,int g,double a,double b,out Point wrist){
            var e=s+new Vector(g*59*Sin(a*PI/180),59*Cos(a*PI/180));
            wrist=e+new Vector(g*50*Sin(b*PI/180),50*Cos(b*PI/180));return e;
        }
        switch(move){
        case Motion.Reach:{
            double a=Mix(11,167,beat),b=Mix(6,177,beat);
            el=arm(sl,-1,a,b,out wl);er=arm(sr,1,a,b,out wr);break;}
        case Motion.Chest:
            el=sl+new Vector(Mix(-7,-38,beat),Mix(56,44,beat));wl=sl+new Vector(Mix(12,-58,beat),Mix(23,-1,beat));
            er=sr+new Vector(Mix(7,38,beat),Mix(56,44,beat));wr=sr+new Vector(Mix(-12,58,beat),Mix(23,-1,beat));
            over=true;break;
        case Motion.HipSide:
            el=sl+new Vector(-33,43);wl=P(x-39,hipY-27);er=sr+new Vector(33,43);wr=P(x+39,hipY-27);
            pl=new Vector(.8,.75);pr=new Vector(-.8,.75);over=true;break;
        case Motion.Breath:
            el=sl+new Vector(-19,53);wl=P(x-19,hipY-42);er=sr+new Vector(17,51);wr=P(x+19,y+52-up);
            pl=new Vector(1,.1);pr=new Vector(-1,-.1);over=true;break;
        case Motion.Balance:{
            double w=12+17*beat;el=arm(sl,-1,w+tilt*3,w-5,out wl);er=arm(sr,1,w-tilt*3,w-5,out wr);break;}
        default:
            el=arm(sl,-1,12+9*beat,7+6*beat,out wl);er=arm(sr,1,12+9*beat,7+6*beat,out wr);break;
        }
        if(!over)FreeArm(sr,er,wr,false,pr);
        FreeLeg(hr,kr,ar,tr,.55,false);FreeLeg(hl,kl,al,tl,-.55,true);
        c.PushTransform(new ScaleTransform(wide,1,upper,y));
        Torso(upper,y,lat,0,up);
        c.Pop();
        Head(upper+3*fwd,y-34-up*.3,fwd*.8,tilt);
        if(over)FreeArm(sr,er,wr,false,pr,true);
        FreeArm(sl,el,wl,true,pl);
        Signs(which,beat,x,al,ar,y);
        if(scale!=1)c.Pop();
    }
    void Signs(int which,double beat,double x,Point al,Point ar,double y){
        switch(move){
        case Motion.SideStep:{
            bool right=(seconds%4+4)%4<2;
            Arrow(P(356,300),P(396,300),11,right?top:idle);Arrow(P(124,300),P(84,300),11,right?idle:top);break;}
        case Motion.Chest:
            Arrow(P(x-116-8*beat,y+92),P(x-146-12*beat,y+92),10,beat>.15?top:idle);
            Arrow(P(x+116+8*beat,y+92),P(x+146+12*beat,y+92),10,beat>.15?top:idle);break;
        case Motion.Reach:
            Arrow(P(x-124,y+14),P(x-124,y-30),11,top);Arrow(P(x+124,y+14),P(x+124,y-30),11,top);break;
        case Motion.HipSide:{
            int g=which<0?-1:1;
            Arrow(P(240+g*104,338-10*beat),P(240+g*146,326-16*beat),11,top);
            double foot=(which<0?ar:al).X;
            Edge(top,4,P(foot-21,411),P(foot+21,411));break;}
        case Motion.Balance:{
            double foot=(which<0?ar:al).X,free=(which<0?al:ar).X;
            Dashes("#7FA0BC",2.4,P(foot-96,214),P(foot-96,392));Dashes("#7FA0BC",2.4,P(foot+96,214),P(foot+96,392));
            Edge(top,4.4,P(foot-24,411),P(foot+24,411));
            Arrow(P(free+which*40,394),P(free+which*40,364),9,top);break;}
        }
    }
}
}
