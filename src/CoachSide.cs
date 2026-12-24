using System;
using System.Windows;
using System.Windows.Media;
using static Vstan.Ui;
using static System.Math;
namespace Vstan {
// Side view and floor positions. Joints are placed facing right; a mirrored copy puts the head on the left.
internal sealed partial class Coach {
    static double Table(double u,double[] at,double[] value){
        if(u<=at[0])return value[0];
        for(int i=1;i<at.Length;i++)if(u<=at[i])return Mix(value[i-1],value[i],(u-at[i-1])/(at[i]-at[i-1]));
        return value[value.Length-1];
    }
    static readonly double[] cut={0,.2,.45,.7,.9,1.06},belly={17,18.5,20,22.5,17,8},spine={19,15.5,16,19,17.5,10};
    // The trunk follows a curve from the hip to the shoulder. A positive bend rounds the back.
    Point Trunk(Point hip,Point shoulder,double bend){
        var d=shoulder-hip;if(d.Length<1)d=new Vector(0,-1);
        d.Normalize();
        var front=new Vector(-d.Y,d.X);
        var mid=Between(hip,shoulder,.5)-front*bend*2;
        Point at(double u)=>P(Sq(1-u)*hip.X+2*u*(1-u)*mid.X+u*u*shoulder.X,Sq(1-u)*hip.Y+2*u*(1-u)*mid.Y+u*u*shoulder.Y);
        Vector to(double u){
            var v=(mid-hip)*(2*(1-u))+(shoulder-mid)*(2*u);v.Normalize();return new Vector(-v.Y,v.X);
        }
        void Tube(string color,double from,double end,double inFront,double behind){
            const int n=14;var pts=new Point[2*n+2];
            for(int i=0;i<=n;i++){
                double u=Mix(from,end,i/(double)n);var o=at(u);var f=to(u);
                pts[i]=o+f*Table(u,cut,belly)*inFront;pts[2*n+1-i]=o-f*Table(u,cut,spine)*behind;
            }
            Area(color,pts);
        }
        Spot("#6C80DF",hip,19.5);
        Tube("#6C80DF",-.1,.2,1.03,1.03);
        Tube(top,.09,1.06,1.04,1.04);
        // Shade along the back and the hem.
        const int m=12;var shade=new Point[2*m+2];
        for(int i=0;i<=m;i++){
            double u=Mix(.09,.98,i/(double)m);var o=at(u);var f=to(u);double w=Table(u,cut,spine)*1.04;
            shade[i]=o-f*w;shade[2*m+1-i]=o-f*(w-7.5*Sin(PI*Min(1,Max(0,(u-.02)/.98)))-1);
        }
        Area("#ABE17C",shade);
        Edge("#B3E579",5,at(.115)+to(.115)*16.5,at(.115)-to(.115)*14.5);
        return at(1.06);
    }
    void NeckHead(Point collar,Point head,double lean,double yaw=.95){
        Limb("#D08262",collar,10.6,Between(collar,head,.55),9.4);
        Limb(skin,collar+(head-collar)*.12,9.8,Between(collar,head,.7),9.6);
        var v=head-collar;v.Normalize();var q=new Vector(-v.Y,v.X);
        Edge("#93C66B",5,collar-q*8.6,collar+q*8.6);
        Head(head.X,head.Y,yaw,lean);
    }
    void Mat(double from,double to){
        if(Plain)return;
        c.DrawRoundedRectangle(B("#4259A6"),null,new Rect(from,401,to-from,9),4.5,4.5);
        c.DrawRoundedRectangle(B("#5C75C9"),null,new Rect(from+3,401,to-from-6,3.4),1.7,1.7);
    }
    double Beat(double period,double rise,double hold,double fall){
        if(extent>=0)return extent;
        double u=(seconds%period+period)%period;back=u>rise+hold && u<rise+hold+fall;
        return Pulse(seconds,period,rise,hold,fall);
    }

    void Profile(){
        // Lying positions are low, so the whole scene moves to the middle of the picture.
        bool low=move==Motion.Dog||move==Motion.Cat||move==Motion.Side||move==Motion.Bridge||move==Motion.Curl;
        Backdrop(!low);
        if(low){
            c.PushTransform(new TranslateTransform(0,move==Motion.Bridge||move==Motion.Curl?-78:-62));
            if(!Plain)Spot("#16263D",P(240,411),206,11);
        }
        Position();
        if(low)c.Pop();
    }
    void Position(){
        switch(move){
            case Motion.Rock:Rocking();break;
            case Motion.HipBack:LegBack();break;
            case Motion.HipOpen:StepBack();break;
            case Motion.Pelvic:Pelvis();break;
            case Motion.Hinge:Hinging();break;
            case Motion.Seat:Chair();break;
            case Motion.Dog:Mirror(BirdDog,true);break;
            case Motion.Cat:Mirror(CatCamel,true);break;
            case Motion.Side:Mirror(SidePlank,side<=0);break;        // the left side is the first one
            case Motion.Bridge:HipBridge();break;
            case Motion.Curl:CurlUp();break;
        }
    }
    void Mirror(Action draw,bool on){
        if(on)c.PushTransform(new ScaleTransform(-1,1,240,0));
        draw();
        if(on)c.Pop();
    }
    void Shade(double x,double w){if(!Plain)Spot("#101F37",P(x,407),w,4.6);}
    // Hands rest on the pelvis, elbows point back.
    void HandsOnWaist(Point s,Point hip,bool near){
        var w=hip+new Vector(near?3:8,-25);var e=s+new Vector(near?-37:-27,47);
        FreeArm(s,e,w,near,new Vector(.86,.5));
    }

    void Rocking(){
        double p=Sin(seconds*2*PI/4),heel=Max(0,p),toe=Max(0,-p);
        double ax=236+4*heel;
        var hip=P(240+9*p,226-12.5*heel);var s=hip+Up(3+2*p)*108;
        Shade(248,44);
        // Heels rise around the toes, toes rise around the heels.
        Point ankle(double x)=>heel>0?P(x+28-28*Cos(.55*heel)+16*Sin(.55*heel),399-28*Sin(.55*heel)-16*Cos(.55*heel)):
            P(x-2*toe,383-toe);
        double turn=heel>0?.55*heel*57.3:-19*toe;
        var an=ankle(ax);var af=ankle(ax+11);af.Y-=4;
        var sf=s+new Vector(4,1);
        FreeArm(sf,sf+Down(-5)*59,sf+Down(-5)*59+Down(16)*50,false);
        FreeLeg(hip+new Vector(4,-2),Bend(hip+new Vector(4,-2),af,80,79,-1),af,turn,1,false);
        FreeLeg(hip,Bend(hip,an,80,79,-1),an,turn,1,true);
        var collar=Trunk(hip,s,-1);
        NeckHead(collar,s+Up(4+2*p)*43,1.5*p);
        FreeArm(s,s+Down(-8)*59,s+Down(-8)*59+Down(13)*50,true);
        Arrow(P(172,378),P(172,344),10,heel>.12?top:idle);Arrow(P(318,378),P(318,344),10,toe>.12?top:idle);
        if(!Plain){Edge(heel>.12?top:"#607FA5",4,P(262,411),P(286,411));Edge(toe>.12?top:"#607FA5",4,P(222,411),P(246,411));}
    }
    void LegBack(){
        double e=Beat(3,1.05,.3,1.2);bool nearMoves=side>0;
        var hip=P(236+3*e,225);var s=hip+Up(3+3.5*e)*108;
        var hf=hip+new Vector(4,-2);
        Shade(240,34);
        Point stand=P(238,383),standFar=P(243,380);
        double w=-(2+24*e);
        void Moving(Point h,bool n){
            var k=h+Down(w)*80;var a=k+Down(w-3)*79;FreeLeg(h,k,a,-w+3*e,1,n);
        }
        HandsOnWaist(s+new Vector(5,1),hf,false);
        if(nearMoves){
            FreeLeg(hf,Bend(hf,standFar,80,79,-1),standFar,0,1,false);Moving(hip,true);
        }else{
            Moving(hf,false);FreeLeg(hip,Bend(hip,stand,80,79,-1),stand,0,1,true);
        }
        var collar=Trunk(hip,s,-1.5);
        NeckHead(collar,s+Up(2)*43,0);
        HandsOnWaist(s,hip,true);
        Arc(top,3.8,hip,178,96,96+27+e*3);
        Dashes("#7FA0BC",2.4,P(306,120),P(306,226));
        if(!Plain)Edge(top,4,P(228,411),P(268,411));
    }
    void StepBack(){
        double e=Beat(5,1.9,.7,1.9);bool nearBack=side>0;
        var hip=P(222+15*e,233+7*e);var s=hip+Up(2)*108;
        Point front=P(278,383),back=P(166,372);double turn=31+7*e;
        Shade(276,34);Shade(166,24);
        var hf=hip+new Vector(4,-2);
        HandsOnWaist(s+new Vector(5,1),hf,false);
        if(nearBack){
            FreeLeg(hf,Bend(hf,front+new Vector(3,-3),80,79,-1),front+new Vector(3,-3),0,1,false);
            FreeLeg(hip,Bend(hip,back,80,79,-1),back,turn,1,true);
        }else{
            FreeLeg(hf,Bend(hf,back+new Vector(3,-3),80,79,-1),back+new Vector(3,-3),turn,1,false);
            FreeLeg(hip,Bend(hip,front,80,79,-1),front,0,1,true);
        }
        var collar=Trunk(hip,s,-.5);
        NeckHead(collar,s+Up(2)*43,0);
        HandsOnWaist(s,hip,true);
        Arrow(P(272+10*e,238+6*e),P(306+15*e,238+6*e),11,e>.1?top:idle);
        Dashes("#7FA0BC",2.4,P(hip.X-62,120),P(hip.X-62,214));
    }
    void Pelvis(){
        double e=Beat(4,1.4,.5,1.5);
        bool tuck=extent>=0||(seconds%4+4)%4<1.9;
        var hip=P(233+13*e,230+2*e);var s=P(243,124);
        Shade(248,44);
        Point an=P(240,383),af=P(251,379);var hf=hip+new Vector(4,-2);
        HandsOnWaist(s+new Vector(5,1),hf,false);
        FreeLeg(hf,Bend(hf,af,80,79,-1),af,0,1,false);
        FreeLeg(hip,Bend(hip,an,80,79,-1),an,0,1,true);
        // The lower back flattens as the pelvis tucks under.
        var collar=Trunk(hip,s,Mix(-8,5.5,e));
        NeckHead(collar,s+Up(2)*43,0);
        HandsOnWaist(s,hip,true);
        var o=P(240,232);
        c.DrawEllipse(null,Stroke("#F5FFD9",2.4),o,46,46);
        // The bottom of the pelvis swings forward, then returns.
        if(tuck)Arc(top,4,o,62,138,52);else Arc(idle,4,o,62,52,138);
    }
    void Hinging(){
        double e=Beat(6,2.4,.6,2.5);
        var hip=P(250-47*e,226+11*e);double lean=3+46*e;var s=hip+Up(lean)*108;
        Shade(248,46);
        Point an=P(244,383),af=P(255,379);var hf=hip+new Vector(4,-2);
        var kn=Bend(hip,an,80,79,-1);var kf=Bend(hf,af,80,79,-1);
        Point hand(Point h,Point k)=>Between(h,k,Mix(.2,.93,e))+new Vector(12,-9);
        var sf=s+new Vector(5,1);
        FreeLeg(hf,kf,af,0,1,false);
        FreeArm(sf,Bend(sf,hand(hf,kf),59,50,1),hand(hf,kf),false);
        FreeLeg(hip,kn,an,0,1,true);
        var collar=Trunk(hip,s,.5);
        NeckHead(collar,s+Up(lean*.93)*43,lean*.86);
        FreeArm(s,Bend(s,hand(hip,kn),59,50,1),hand(hip,kn),true);
        Arrow(P(hip.X-36,hip.Y-4),P(hip.X-72,hip.Y-4),11,e>.06?top:idle);
        // A straight guide next to the back.
        var u=Up(lean);var off=new Vector(-u.Y,u.X)*-38;off=new Vector(u.Y,-u.X)*38;
        Dashes(e>.06?"#D8F7AE":"#7FA0BC",2.6,hip+off,s+u*30+off);
    }
    void Chair(){
        double u=Beat(7.4,2.6,.8,3.2);
        double go=Ease(Min(1,u*1.12)),rise=Ease(Max(0,(u-.2)/.8)),swing=Sin(PI*Min(1,u*1.08));
        var hip=P(Mix(188,257,go),Mix(301,225,rise));
        double lean=Mix(7,2,u)+35*Max(0,swing);
        var s=hip+Up(lean)*108;
        const string wood="#7F95B5",light="#A3B4CC";
        Shade(214,78);
        Edge(wood,6,P(150,330),P(144,400));Edge(wood,6,P(207,330),P(211,400));
        Edge(wood,8,P(150,324),P(139,226));Edge(light,10,P(148,324),P(212,324));
        Point an=P(258,383),af=P(269,379);var hf=hip+new Vector(4,-2);
        var kn=Bend(hip,an,80,79,-1);var kf=Bend(hf,af,80,79,-1);
        Point hand(Point sh,Point h,Point k){
            var rest=Between(h,k,.74)+new Vector(0,-21);var reach=sh+new Vector(80,34);var hang=sh+new Vector(9,108);
            return u<.45?Between(rest,reach,Ease(u/.45)):Between(reach,hang,Ease((u-.45)/.55));
        }
        var sf=s+new Vector(5,1);
        FreeLeg(hf,kf,af,0,1,false);
        FreeArm(sf,Bend(sf,hand(sf,hf,kf),59,50,1),hand(sf,hf,kf),false);
        FreeLeg(hip,kn,an,0,1,true);
        var collar=Trunk(hip,s,1.2*Max(0,swing));
        NeckHead(collar,s+Up(lean*.72)*43,lean*.5);
        FreeArm(s,Bend(s,hand(s,hip,kn),59,50,1),hand(s,hip,kn),true);
        Lift(P(352,318),P(352,268),11,top);
    }
    // The arrow turns around while the body returns.
    void Lift(Point a,Point b,double size,string color){if(back)Arrow(b,a,size,color);else Arrow(a,b,size,color);}

    // Hands under the shoulders, knees under the pelvis. The near side is on the right of the viewer.
    void Quadruped(double arm,double leg,bool nearArm,double bend,double hang,double lift){
        var hip=P(214,310-lift*.6);var s=P(319,285-lift*.35);
        var hf=hip+new Vector(6,-4);var sf=s+new Vector(5,-3);
        Mat(52,428);
        Point kneel=P(212,389),palm=P(330,391);
        void Leg(Point h,bool n,double e){
            var off=n?new Vector(0,0):new Vector(7,-4);
            if(e<=0){var k=kneel+off;FreeLeg(h,k,k+new Vector(-78,3),150,1,n);return;}
            double b=-Mix(1,87,e),flex=Mix(91,5,Ease(Min(1,e*1.15)));
            var kk=h+Down(b)*80;FreeLeg(h,kk,kk+Down(b-flex)*79,Mix(150,96,e),1,n);
        }
        void Hand(Point sh,bool n,double e){
            var off=n?new Vector(0,0):new Vector(8,-4);
            if(e<=0){var w=palm+off;FreeArm(sh,Bend(sh,w,59,50,1),w,n,new Vector(1,.05));return;}
            double a=Mix(4,97,e);var elbow=sh+Down(a-Mix(9,2,e))*59;
            FreeArm(sh,elbow,elbow+Down(a+Mix(8,2,e))*50,n,e>.6?(Vector?)null:new Vector(1,.2));
        }
        // Opposite arm and leg: the far arm works together with the near leg.
        Hand(sf,false,nearArm?0:arm);Leg(hf,false,nearArm?leg:0);
        Leg(hip,true,nearArm?0:leg);
        var collar=Trunk(hip,s,bend);
        var head=s+new Vector(41-5*Max(0,hang),-3+26*hang);
        NeckHead(collar,head,76+34*hang);
        Hand(s,true,nearArm?arm:0);
    }
    void BirdDog(){
        double e=Beat(6.4,1.2,2.6,1.2);
        // Without a session the two diagonals take turns.
        bool nearArm=extent>=0||side!=0?side<0:(int)(seconds/6.4)%2==1;
        Quadruped(e,e,nearArm,2.5,.02,0);
        if(e>.55){
            Arrow(P(453,264),P(476,261),8,top);Arrow(P(29,302),P(6,302),8,top);
        }
        Dashes(e>.4?"#D8F7AE":"#7FA0BC",2.6,P(204,265),P(322,241));
    }
    void CatCamel(){
        double e=extent>=0?extent:(1-Cos(seconds*2*PI/6))*.5;
        Quadruped(0,0,true,Mix(-10,21,e),Mix(-.62,1.0,e),Mix(-3,6,e));
        // The arrow shows where the back goes now, not where it is.
        double y=Mix(252,226,e);bool up=extent>=0?!back:(seconds%6+6)%6<3;
        Arrow(P(264,up?y+2:y-28),P(264,up?y-28:y+2),11,top);
    }
    void HipBridge(){
        double e=Beat(8,1.8,2.8,2.0);
        Mat(44,404);
        var s=P(136,382);var hip=P(Mix(243,235,e),Mix(385,338,e));
        Point an=P(311,383),af=P(320,379);var hf=hip+new Vector(5,-4);
        var sf=s+new Vector(4,-3);
        FreeArm(sf,sf+new Vector(56,6),sf+new Vector(106,9),false,new Vector(1,0));
        FreeLeg(hf,Bend(hf,af,80,79,-1),af,0,1,false);
        FreeLeg(hip,Bend(hip,an,80,79,-1),an,0,1,true);
        var collar=Trunk(hip,s,-1);
        NeckHead(collar,P(92,379),-88);
        FreeArm(s+new Vector(0,4),s+new Vector(57,12),s+new Vector(107,13),true,new Vector(1,0));
        Lift(P(214,Mix(338,290,e)),P(214,Mix(300,252,e)),11,e>.08?top:idle);
        if(e>.5)Dashes("#D8F7AE",2.6,P(150,340),P(284,282));
    }
    void CurlUp(){
        double e=Beat(9,1.1,3.6,1.1);
        Mat(30,446);
        var hip=P(250,385);var s=P(142+3*e,383-11*e);
        bool nearBent=side>0;           // the far leg is the left one
        Point bent=P(318,383),flat=P(408,387);var hf=hip+new Vector(5,-3);
        void Bent(Point h,bool n){var a=bent+(n?new Vector(0,0):new Vector(6,-3));FreeLeg(h,Bend(h,a,80,79,-1),a,0,1,n);}
        void Flat(Point h,bool n){var a=flat+(n?new Vector(0,0):new Vector(4,-5));FreeLeg(h,Between(h,a,.503)+new Vector(0,-3),a,-84,1,n);}
        if(nearBent)Flat(hf,false);else Bent(hf,false);
        var collar=Trunk(hip,s,Mix(-1.5,-.5,e));
        NeckHead(collar,P(97+5*e,378-19*e),-88+15*e);
        if(nearBent)Bent(hip,true);else Flat(hip,true);
        // The hands keep the natural curve of the lower back.
        FreeArm(s+new Vector(2,6),P(192,396),P(228,397),true,new Vector(1,-.1));
        Lift(P(96,Mix(338,328,e)),P(96,Mix(308,292,e)),10,e>.08?top:idle);
        c.DrawEllipse(null,Stroke("#F5FFD9",2.4),P(214,381),31,25);
    }
    // Seen from the front: the lower forearm and knee support the body, the pelvis rises to a straight line.
    void SidePlank(){
        double e=Beat(7.5,1.1,3.4,1.1);
        double g=Mix(34,18,e),sin=Sin(g*PI/180),cos=Cos(g*PI/180);
        Vector turn(double x,double y)=>new Vector(x*sin+y*cos,-x*cos+y*sin);
        var low=P(140,334);var o=low-turn(-34,9);
        Point shoulder=o+turn(34,9),hipLow=o+turn(-19,119),hipTop=o+turn(19,119);
        Mat(62,430);
        Point kneeLow=P(320,389),kneeTop=P(323,366),footLow=P(384,389),footTop=P(388,371);
        FreeLeg(hipLow,kneeLow,footLow,-112,-.6,false);
        FreeArm(low,P(141,391),P(98,396),false,new Vector(-1,0));
        FreeLeg(hipTop,kneeTop,footTop,-112,-.6,true);
        c.PushTransform(new RotateTransform(-(90-g),o.X,o.Y));
        Torso(o.X,o.Y,1,0,0);
        Head(o.X+1,o.Y-34,.1,Mix(6,2,e));
        c.Pop();
        var waist=o+turn(27,92);
        FreeArm(shoulder,Bend(shoulder,waist,59,50,-1),waist,true,turn(-.6,1));
        Lift(P(272,Mix(300,284,e)),P(272,Mix(266,242,e)),11,e>.08?top:idle);
    }
}
}
