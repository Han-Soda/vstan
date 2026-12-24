#if QA
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Media.Media3D;
namespace Vstan {
// A drawn person in a drawn room goes through the real pose model. This is the closest check without a camera:
// BodyChecks is much faster, but it does not know which mistakes the model makes. Metres, the camera looks along -Z.
internal sealed class Mesh {
    internal readonly List<Point3D> P=new List<Point3D>();internal readonly List<int> I=new List<int>();
    void Grid(int rows,int n){
        for(int i=0;i+1<rows;i++)for(int k=0;k<n;k++){int p=i*n+k,q=i*n+(k+1)%n;foreach(int v in new[]{p,q,p+n,q,q+n,p+n})I.Add(v);}
    }
    // A capsule between two joints.
    internal static Mesh Tube(Point3D a,Point3D b,double r1,double r2){
        const int n=14,cap=4;
        var d=b-a;if(d.Length<1e-6)d=new Vector3D(0,1,0);d.Normalize();
        var e1=Vector3D.CrossProduct(d,Math.Abs(d.Y)<.9?new Vector3D(0,1,0):new Vector3D(1,0,0));e1.Normalize();var e2=Vector3D.CrossProduct(d,e1);
        var m=new Mesh();
        void ring(Point3D c,double r){for(int k=0;k<n;k++){double q=2*Math.PI*k/n;m.P.Add(c+e1*(Math.Max(.0005,r)*Math.Cos(q))+e2*(Math.Max(.0005,r)*Math.Sin(q)));}}
        for(int i=0;i<=cap;i++){double p=-Math.PI/2+Math.PI/2*i/cap;ring(a+d*(r1*Math.Sin(p)),r1*Math.Cos(p));}
        for(int i=0;i<=cap;i++){double p=Math.PI/2*i/cap;ring(b+d*(r2*Math.Sin(p)),r2*Math.Cos(p));}
        m.Grid(2*cap+2,n);return m;
    }
    // Horizontal ellipses along the trunk: height, half width, half depth, shift forward.
    internal static Mesh Loft(Point3D o,Vector3D up,Vector3D right,Vector3D front,double scale,params double[][] rings){
        const int n=22;var m=new Mesh();
        foreach(var r in rings)for(int k=0;k<n;k++){double q=2*Math.PI*k/n;m.P.Add(o+up*(r[0]*scale)+right*(r[1]*scale*Math.Cos(q))+front*((r[2]*Math.Sin(q)+r[3])*scale));}
        m.Grid(rings.Length,n);return m;
    }
    internal static Mesh Ball(Point3D c,double rx,double ry,double rz,double from=-90){
        const int n=18,s=10;var m=new Mesh();
        for(int i=0;i<=s;i++){double p=(from+(90-from)*i/s)*Math.PI/180;for(int k=0;k<n;k++){double q=2*Math.PI*k/n;m.P.Add(new Point3D(c.X+rx*Math.Cos(p)*Math.Cos(q),c.Y+ry*Math.Sin(p),c.Z+rz*Math.Cos(p)*Math.Sin(q)));}}
        m.Grid(s+1,n);return m;
    }
    internal static Mesh Quad(Point3D a,Point3D b,Point3D c,Point3D d){
        const int k=24;var m=new Mesh();
        for(int i=0;i<=k;i++)for(int j=0;j<=k;j++){double u=(double)i/k,v=(double)j/k;var x=a+(b-a)*u;var y=d+(c-d)*u;m.P.Add(x+(y-x)*v);}
        for(int i=0;i<k;i++)for(int j=0;j<k;j++){int o=i*(k+1)+j;foreach(int q in new[]{o,o+1,o+k+1,o+1,o+k+2,o+k+1})m.I.Add(q);}
        return m;
    }
}
// A small z-buffer renderer with smooth shading. It needs neither windows nor WPF.
internal sealed class Raster {
    internal const int W=640,H=360;
    readonly float[] depth=new float[W*H];readonly Random grain=new Random(5);
    internal readonly byte[] Px=new byte[W*H*4];
    internal double Cam,Tilt,Fov;
    static readonly Vector3D key=Unit(.35,.75,.8),fill=Unit(-.7,.1,.6);
    static Vector3D Unit(double x,double y,double z){var v=new Vector3D(x,y,z);v.Normalize();return v;}
    internal void Clear(){Array.Clear(depth,0,depth.Length);for(int i=0;i<Px.Length;i+=4){Px[i]=Px[i+1]=Px[i+2]=90;Px[i+3]=255;}}
    internal void Draw(Mesh m,Color c){
        int n=m.P.Count;var norm=new Vector3D[n];double[] sx=new double[n],sy=new double[n],sz=new double[n],light=new double[n];
        for(int i=0;i<m.I.Count;i+=3){var a=m.P[m.I[i]];var f=Vector3D.CrossProduct(m.P[m.I[i+1]]-a,m.P[m.I[i+2]]-a);for(int k=0;k<3;k++)norm[m.I[i+k]]+=f;}
        double t=Tilt*Math.PI/180,cs=Math.Cos(t),sn=Math.Sin(t),far=W*.5/Math.Tan(Fov*Math.PI/360);var eye=new Point3D(0,Cam,0);
        for(int i=0;i<n;i++){
            var p=m.P[i];double y=p.Y-Cam,z=-p.Z*cs+y*sn,u=y*cs+p.Z*sn;sz[i]=z;if(z>.03){sx[i]=W*.5+far*p.X/z;sy[i]=H*.5-far*u/z;}
            var q=norm[i];if(q.LengthSquared>0)q.Normalize();if(Vector3D.DotProduct(q,eye-p)<0)q=-q;
            light[i]=.42+.58*Math.Max(0,Vector3D.DotProduct(q,key))+.17*Math.Max(0,Vector3D.DotProduct(q,fill));
        }
        for(int i=0;i<m.I.Count;i+=3){
            int a=m.I[i],b=m.I[i+1],d=m.I[i+2];if(sz[a]<=.03||sz[b]<=.03||sz[d]<=.03)continue;
            double x0=sx[a],y0=sy[a],x1=sx[b],y1=sy[b],x2=sx[d],y2=sy[d],area=(x1-x0)*(y2-y0)-(x2-x0)*(y1-y0);if(Math.Abs(area)<1e-9)continue;
            int left=(int)Math.Max(0,Math.Floor(Math.Min(x0,Math.Min(x1,x2)))),right=(int)Math.Min(W-1,Math.Ceiling(Math.Max(x0,Math.Max(x1,x2))));
            int top=(int)Math.Max(0,Math.Floor(Math.Min(y0,Math.Min(y1,y2)))),low=(int)Math.Min(H-1,Math.Ceiling(Math.Max(y0,Math.Max(y1,y2))));
            for(int y=top;y<=low;y++)for(int x=left;x<=right;x++){
                double px=x+.5,py=y+.5,w1=((px-x0)*(y2-y0)-(x2-x0)*(py-y0))/area,w2=((x1-x0)*(py-y0)-(px-x0)*(y1-y0))/area,w0=1-w1-w2;if(w0<-1e-6||w1<-1e-6||w2<-1e-6)continue;
                float z=(float)(w0/sz[a]+w1/sz[b]+w2/sz[d]);int o=y*W+x;if(z<=depth[o])continue;
                depth[o]=z;double l=w0*light[a]+w1*light[b]+w2*light[d];o*=4;
                Px[o]=(byte)Math.Min(255,c.B*l);Px[o+1]=(byte)Math.Min(255,c.G*l);Px[o+2]=(byte)Math.Min(255,c.R*l);
            }
        }
    }
    // The noise of a cheap sensor, so that no two frames are equal.
    internal void Noise(){for(int i=0;i<Px.Length;i+=4){int g=grain.Next(-3,4);for(int k=0;k<3;k++)Px[i+k]=(byte)Math.Max(0,Math.Min(255,Px[i+k]+g));}}
}
internal sealed class Doll {
    internal sealed class Pose {
        internal double X,Z,Lift,Lower,Lean,Shrug,Back,Roll,Heel;      // Back: the pelvis behind the feet
        internal double KneeL,KneeR,SideL,SideR,BehindL,BehindR;       // knee lift in degrees, the foot to the side and back in metres
        internal bool Sit;internal double Seat=.53;                    // height of the hip joint
        internal int Arms;internal double Swing;                       // 0 hanging, 2 on the waist, 3 swinging, 4 raised
    }
    internal double Tall,Cam,Tilt,Fov;
    Color shirt,pants,wall;int decor;double behind;
    readonly Raster view=new Raster();
    double Pelvis=>.530*Tall;
    internal Doll(Random q,double lowTilt,double highTilt){
        Tall=Between(q,1.68,1.90);Cam=Between(q,.82,1.06);Tilt=Between(q,lowTilt,highTilt);Fov=Between(q,58,80);
        shirt=Pick(q,0x46546E,0xC4C4BE,0x2C2E34,0x784640,0x567860);pants=Pick(q,0x303A56,0x26262A,0x70685C,0x4A4E54);wall=Pick(q,0xD6CFC4,0xB6C0C6,0x787470,0xE4E2DE);
        decor=q.Next(8);behind=Between(q,2.6,4);
    }
    internal static double Between(Random q,double a,double b)=>a+(b-a)*q.NextDouble();
    static Color Rgb(int v)=>Color.FromRgb((byte)(v>>16),(byte)(v>>8),(byte)v);
    static Color Pick(Random q,params int[] from)=>Rgb(from[q.Next(from.Length)]);
    // Two bones from a joint to a target.
    static Point3D Bend(Point3D a,Point3D t,double l1,double l2,Vector3D pole,out Point3D end){
        var v=t-a;double d=v.Length;if(d<1e-6){end=t;return a;}
        double len=Math.Min(d,l1+l2-.002);v.Normalize();end=a+v*len;
        double x=(l1*l1-l2*l2+len*len)/(2*len),h=Math.Sqrt(Math.Max(0,l1*l1-x*x));
        var p=pole-v*Vector3D.DotProduct(pole,v);if(p.Length<1e-6)p=new Vector3D(1,0,0);p.Normalize();
        return a+v*x+p*h;
    }
    internal byte[] Render(Pose p){
        view.Cam=Cam;view.Tilt=Tilt;view.Fov=Fov;view.Clear();
        void add(Mesh m,Color c)=>view.Draw(m,c);
        Point3D at(double x,double y,double z)=>new Point3D(x,y,z-behind);
        add(Mesh.Quad(at(-6,-.1,0),at(6,-.1,0),at(6,3.6,0),at(-6,3.6,0)),wall);
        add(Mesh.Quad(new Point3D(-6,0,0),new Point3D(6,0,0),at(6,0,0),at(-6,0,0)),Rgb(0x8C7056));
        if((decor&1)!=0)add(Mesh.Quad(at(.75,0,.03),at(1.6,0,.03),at(1.6,2.05,.03),at(.75,2.05,.03)),Rgb(0xEEEAE2));                       // a door
        if((decor&2)!=0)for(int i=0;i<4;i++){                                                                                          // shelves
            double y=.35+.42*i;add(Mesh.Quad(at(-1.7,y,.3),at(-.65,y,.3),at(-.65,y+.03,.3),at(-1.7,y+.03,.3)),Rgb(0x694A32));
            for(int k=0;k<7;k++)add(Mesh.Quad(at(-1.62+k*.13,y+.03,.31),at(-1.54+k*.13,y+.03,.31),at(-1.54+k*.13,y+.28+.02*(k%3),.31),at(-1.62+k*.13,y+.28+.02*(k%3),.31)),Rgb(new[]{0xCD5C5C,0x4682B4,0x556B2F,0xDAA520,0x696969}[(k+i)%5]));
        }
        if((decor&4)!=0)add(Mesh.Quad(at(-.5,1.25,.02),at(.35,1.25,.02),at(.35,1.85,.02),at(-.5,1.85,.02)),Rgb(0x5C788A));               // a picture

        Color skin=Rgb(0xE0AC8C),hair=Rgb(0x3C2A1E);
        double k0=Tall/1.78,a=p.Lean*Math.PI/180,thigh=.245*Tall,shank=.246*Tall;
        var up=new Vector3D(0,Math.Cos(a),Math.Sin(a));var right=new Vector3D(1,0,0);var front=new Vector3D(0,-Math.Sin(a),Math.Cos(a));
        var hips=new Point3D(p.X,p.Sit?p.Seat:Pelvis+p.Lift-p.Lower,-(p.Z+p.Back));var neck=hips+up*(.288*Tall)+right*p.Roll;double s0=p.Shrug/k0;
        add(Mesh.Loft(hips,up,right,front,k0,new[]{-.10,.10,.07,0},new[]{-.06,.155,.105,0},new[]{.02,.168,.115,0},new[]{.07,.160,.112,0}),pants);
        add(Mesh.Loft(hips+right*(p.Roll*.5),up,right,front,k0,new[]{.03,.172,.122,0},new[]{.10,.160,.115,0},new[]{.20,.150,.108,.005},new[]{.32,.166,.118,.008},new[]{.42,.178,.112,.004},
            new[]{.49+s0*.6,.165,.088,0},new[]{.535+s0*.5,.095,.066,0},new[]{.56+s0*.2,.058,.055,0}),shirt);
        add(Mesh.Tube(neck+up*(.02*k0),neck+up*(.13*k0)+front*(.015*k0),.054*k0,.050*k0),skin);
        var head=neck+up*(.215*k0)+front*(.028*k0);Point3D face(double x,double y,double z)=>head+new Vector3D(x*k0,y*k0,z*k0);
        add(Mesh.Ball(head,.076*k0,.112*k0,.094*k0),skin);add(Mesh.Ball(face(0,.022,-.014),.083*k0,.112*k0,.096*k0,18),hair);add(Mesh.Ball(face(0,.01,-.035),.081*k0,.10*k0,.075*k0),hair);
        add(Mesh.Ball(face(0,-.014,.096),.013*k0,.022*k0,.016*k0),skin);add(Mesh.Ball(face(0,-.052,.082),.026*k0,.006*k0,.010*k0),Rgb(0xAA5C54));
        foreach(int s in new[]{-1,1}){
            add(Mesh.Ball(face(s*.030,.012,.086),.0125*k0,.008*k0,.008*k0),Rgb(0x282222));
            add(Mesh.Quad(face(s*.017,.030,.092),face(s*.045,.031,.084),face(s*.045,.036,.084),face(s*.017,.036,.092)),hair);
            add(Mesh.Ball(face(s*.078,0,0),.012*k0,.028*k0,.018*k0),skin);
            // arms
            var shoulder=neck+right*(s*.182*k0)+up*(-.045*k0+p.Shrug);double upper=.29*k0,lower=.27*k0;Point3D elbow,wrist;
            if(p.Arms==2)elbow=Bend(shoulder,hips+right*(s*.175*k0)+up*(.10*k0)+front*(.05*k0),upper,lower,new Vector3D(s,0,-.5),out wrist);
            else if(p.Arms==3){double q=s*p.Swing*30*Math.PI/180;elbow=shoulder+new Vector3D(s*.05,-upper*Math.Cos(q),upper*Math.Sin(q));wrist=elbow+new Vector3D(-s*.01,-lower*Math.Cos(q+.45),lower*Math.Sin(q+.45));}
            else if(p.Arms==4){double q=(8+165*p.Swing)*Math.PI/180,q2=(4+174*p.Swing)*Math.PI/180;elbow=shoulder+new Vector3D(s*upper*Math.Sin(q),-upper*Math.Cos(q),.02);wrist=elbow+new Vector3D(s*lower*Math.Sin(q2),-lower*Math.Cos(q2),.02);}
            else{elbow=shoulder+new Vector3D(s*.055*k0,-upper*.98,-.01);wrist=elbow+new Vector3D(s*.015*k0,-lower*.98,.05*k0);}
            var sleeve=shoulder+(elbow-shoulder)*.62;var hand=wrist-elbow;if(hand.Length>1e-6)hand.Normalize();
            add(Mesh.Ball(shoulder,.062*k0,.058*k0,.062*k0),shirt);add(Mesh.Tube(shoulder,sleeve,.056*k0,.051*k0),shirt);add(Mesh.Tube(sleeve,elbow,.043*k0,.038*k0),skin);
            add(Mesh.Tube(elbow,wrist,.038*k0,.027*k0),skin);add(Mesh.Ball(wrist+hand*(.05*k0),.038*k0,.045*k0,.030*k0),skin);
            // legs
            double lift=s<0?p.KneeL:p.KneeR,side=s<0?p.SideL:p.SideR,back=s<0?p.BehindL:p.BehindR;var hip=hips+new Vector3D(s*.088*k0,-.01,0);Point3D knee,ankle;
            if(p.Sit){knee=hip+new Vector3D(s*.05,0,thigh);ankle=knee+new Vector3D(0,-shank*.98,.03);}
            else if(lift>0){double q=lift*Math.PI/180;knee=hip+new Vector3D(s*.01,-thigh*Math.Cos(q),thigh*Math.Sin(q));ankle=knee+new Vector3D(0,-shank*.95,-shank*.25);}
            else knee=Bend(hip,new Point3D(p.X+s*(.10*k0+side),.085*k0+p.Heel+Math.Max(0,p.Lift-p.Heel),-(p.Z+back)),thigh,shank,new Vector3D(s*.12,0,1),out ankle);
            add(Mesh.Tube(hip,knee,.088*k0,.060*k0),pants);add(Mesh.Tube(knee,ankle,.058*k0,.040*k0),pants);
            add(Mesh.Tube(ankle+new Vector3D(0,-.03,-.03),ankle+new Vector3D(0,-.05-p.Heel*.6,.15),.038*k0,.030*k0),Rgb(0xEBEBEB));
        }
        view.Noise();return view.Px;
    }
    // Height of the shoulders, height of the pelvis and width of the shoulders in the picture, without the model.
    internal double[] Place(double z){
        double t=Tilt*Math.PI/180,f=.5/Math.Tan(Fov*Math.PI/360);
        (double x,double y) see(double x,double h){double y=h-Cam,d=z*Math.Cos(t)+y*Math.Sin(t),u=y*Math.Cos(t)-z*Math.Sin(t);return(.5+f*x/d,.5-f*u/d*Raster.W/Raster.H);}
        var a=see(-.156*Tall/1.78,.818*Tall-.045);return new[]{a.y,see(0,Pelvis).y,1-2*a.x};
    }
    // Nobody stands still: every frame is a little different.
    internal static Pose Stand(Random q,double z,double x=0)=>new Pose{X=x+Between(q,-.012,.012),Z=z+Between(q,-.012,.012),Lean=Between(q,-1.5,2.5)};
    internal static Pose Move(Motion m,double t,int side,double k,double z,double x,Random q){
        double w(double period)=>(1-Math.Cos(2*Math.PI*t/period))*.5;double s(double period)=>Math.Sin(2*Math.PI*t/period);
        var p=Stand(q,z,x);bool l=side<0;int to=l?1:-1;
        switch(m){
            case Motion.March:case Motion.Stride:{double v=s(m==Motion.March?1.67:1.5),rise=(m==Motion.March?46:60)*k;p.Arms=3;p.Swing=v*k;if(v>0)p.KneeL=rise*v;else p.KneeR=-rise*v;p.X+=.02*v;break;}
            case Motion.SideStep:p.X+=.25*k*Math.Sin(2*Math.PI*(t-1)/4);p.Lower=.015*k*w(2);p.SideL=p.SideR=.10*Math.Abs(Math.Cos(2*Math.PI*(t-1)/4));break;
            case Motion.Heels:p.Lift=p.Heel=.075*k*w(3.33);p.Z-=.015*w(3.33);break;
            case Motion.Rock:p.Lift=p.Heel=.05*k*Math.Max(0,s(4));p.Z-=.05*k*s(4);break;
            case Motion.Sway:p.X+=.10*k*s(4);p.Lower=.015*k*w(2);break;
            case Motion.Shoulders:p.Shrug=.05*k*w(4);p.Z+=.01*s(4);break;
            case Motion.Chest:p.Arms=4;p.Swing=.5*Math.Min(1,w(5)*k);p.Lean-=2*w(5)*k;break;
            case Motion.Reach:p.Shrug=.07*k*w(6);p.Arms=w(6)>.02?4:0;p.Swing=w(6);p.Lift=.01*w(6);break;
            case Motion.HipSide:{double e=w(3)*k;p.Arms=2;p.X+=to*.04*e;p.Roll=to*.03*e;if(l)p.SideL=.30*e;else p.SideR=.30*e;break;}
            case Motion.HipBack:{double e=w(3)*k;p.Arms=2;p.Lean+=8*e;if(l)p.BehindL=.34*e;else p.BehindR=.34*e;break;}
            case Motion.Balance:{double e=Math.Min(1,t/1.2),rise=(52+30*(k-.8))*e;p.Arms=2;p.X+=to*.05*e+.012*Math.Sin(t*3);if(l)p.KneeL=rise;else p.KneeR=rise;break;}
            case Motion.HipOpen:{double go=Math.Min(1,t/.8),e=w(5)*go;p.Arms=2;p.Lower=(.04+.03*e)*go;p.Back=(.27-.08*e)*go;if(l)p.BehindL=.52*go;else p.BehindR=.52*go;break;}
            case Motion.Pelvic:p.Arms=2;p.Lower=.02*k*w(4)+.005;p.Back=-.04*k*w(4);p.Lean-=3*w(4);break;
            case Motion.Hinge:{double e=w(6)*k;p.Arms=2;p.Back=.17*e;p.Lean+=46*e;p.Lower=.04*e;break;}
            case Motion.Breath:p.Shrug=.012*w(9);break;
        }
        return p;
    }
    // The program calibrates the doll with its own sampler. When it asks for a step back, the doll makes it.
    internal Calibration Calibrate(PoseModel model,Random q,ref double z){
        var c=new Calibration{DeviceId="doll",Aspect=(double)Raster.W/Raster.H,SitY=2,SitWidth=.4};var s=new Sampler();int bad=0;
        for(int i=0;i<160;i++){
            if(s.Add(model.Predict(Render(Stand(q,z)),Raster.W,Raster.H),true,c)){
                // The shoulders of the same person at the desk.
                double t=Tilt*Math.PI/180,f=.5/Math.Tan(Fov*Math.PI/360),h=.53+.285*Tall-.045-Cam,d=.62*Math.Cos(t)+h*Math.Sin(t);
                c.SitY=.5-f*(h*Math.Cos(t)-.62*Math.Sin(t))/d*Raster.W/Raster.H;c.SitWidth=2*f*.156*Tall/1.78/d;return c.Valid()?c:null;
            }
            if(s.Filled>0)bad=Math.Max(0,bad-1);else if(++bad>=7){bad=0;z+=Between(q,.12,.25);if(z>2.6)return null;}
        }
        return null;
    }
    internal void Save(string file){using(var f=File.Create(file)){var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(BitmapSource.Create(Raster.W,Raster.H,96,96,PixelFormats.Bgra32,null,view.Px,Raster.W*4)));enc.Save(f);}}
}
internal sealed partial class Shell {
    // With a folder the rooms are chosen so that the calibration looks like the one in a copy of real data.
    // Prints results and relative numbers only. Every room has its own thread and its own copy of the model.
    internal void DollChecks(string folder){
        Calibration real=null;if(folder!=null){real=new Vault(folder).Read(DateTime.Today).Profile;if(real==null||!real.Valid())throw new Exception("No calibration in the copy");}
        var rooms=new List<(Doll d,double z,Calibration c)>();
        using(var model=new PoseModel()){
            var r=new Random(21);var shift=new double[3];int known=0;      // the model sees the joints a little differently than the geometry
            double[] goal=real==null?null:new[]{real.StandY,real.StandHip,real.StandWidth};
            for(int i=0;rooms.Count<8 && i<9000;i++){
                var d=new Doll(r,real==null?6:4,real==null?24:30);double z=Doll.Between(r,1.1,1.9);
                if(real!=null){
                    double best=9;for(double y=.95;y<=2.6;y+=.02){var g=d.Place(y);double e=0;for(int n=0;n<3;n++)e+=Math.Abs(g[n]+shift[n]-goal[n]);if(e<best){best=e;z=y;}}
                    if(best>.03)continue;
                }
                var c=d.Calibrate(model,r,ref z);if(c==null)continue;
                if(real!=null){
                    var g=d.Place(z);var got=new[]{c.StandY,c.StandHip,c.StandWidth};double e=0;known++;
                    for(int n=0;n<3;n++){shift[n]+=(got[n]-g[n]-shift[n])/known;e+=Math.Abs(got[n]-goal[n]);}
                    if(e>.07)continue;
                    c.SitY=real.SitY+c.StandY-real.StandY;c.SitWidth=real.SitWidth;if(!c.Valid())continue;
                }
                d.Render(Doll.Stand(r,z));d.Save(Path.Combine(Check.folder,"doll-"+rooms.Count+".png"));rooms.Add((d,z,c));
            }
        }
        Yes(rooms.Count==8,"Rooms with a drawn person: "+rooms.Count);
        var moves=Library.All.Where(e=>!e.Timer).ToList();var why=new List<string>();var seen=new DollNote[moves.Count];
        for(int i=0;i<moves.Count;i++)seen[i]=new DollNote();
        double most=0;
        Parallel.For(0,rooms.Count,i=>{
            var (d,z,c)=rooms[i];
            using(var model=new PoseModel()){
                Body see(Doll.Pose p)=>model.Predict(d.Render(p),Raster.W,Raster.H);
                for(int n=0;n<moves.Count;n++){
                    var ex=moves[n];var q=new Random(i*17+n);double off=new[]{0,.08,-.05,.14}[(i+n)%4],k=new[]{1,.8,1.15}[(i+n)%3],x=Doll.Between(q,-.06,.06);
                    var s=new Session();s.Blocks.Add(Block.Standing(Library.Get("march"),4));s.Blocks.Add(Block.Standing(ex,ex.Seconds));s.Blocks.Add(Block.Calm(4));var f=new Flow(s);
                    double t=0,since=0,upright=-1,began=-1;Stage now=null;bool was=false;int frames=0,unclear=0,stops=0;
                    while(!f.Finished && t<s.Seconds+45){
                        if(f.Step!=now){now=f.Step;since=t;}
                        // After a stop the person stands straight for a moment and goes on.
                        double inside=t-Math.Max(since+.7,upright);
                        var b=see(began<0||inside<0?Doll.Stand(q,z+off,x):Doll.Move(f.Now.Ex.Motion,inside,f.Step.Side,k,z+off,x,q));frames++;if(!b.Pelvis)unclear++;
                        f.Observe(t,c,b);bool ok=f.Finished||f.Confirmed;if(ok&&began<0)began=t;
                        if(was&&!ok){stops++;upright=t+1.6;double h=c.StandHip-c.StandY;lock(why)why.Add($"{f.Now.Ex.Id} in room {i}: {f.Proof.Message} shoulders {(b.Shoulder-c.StandY)/h:F2} pelvis {(b.Hip-c.StandHip)/h:F2} width {b.Width/c.StandWidth:F2}");}
                        was=ok;t+=Doll.Between(q,.168,.205);
                    }
                    lock(why){var o=seen[n];o.Stops+=stops;o.Frames+=frames;o.Unclear+=unclear;o.Wait+=began<0?45:began;if(!f.Finished){o.Open++;why.Add(ex.Id+" is not finished in room "+i);}}
                    // Somebody who sits down in the middle of a movement gets nothing.
                    if(n%3!=0)continue;
                    s=new Session();s.Blocks.Add(Block.Standing(ex,ex.Seconds));f=new Flow(s);
                    for(t=0;t<2.6;t+=.19)f.Observe(t,c,see(Doll.Stand(q,z)));
                    double had=f.Earned,at=z+Doll.Between(q,-.3,.4),seat=Doll.Between(q,.50,.58);
                    for(int v=0;v<45;v++,t+=.19){var p=Doll.Stand(q,at);p.Sit=true;p.Seat=seat;f.Observe(t,c,see(p));}
                    lock(why)most=Math.Max(most,f.Earned-had);
                }
            }
        });
        for(int n=0;n<moves.Count;n++){var o=seen[n];Console.WriteLine($"  {moves[n].Id,-10} stops {o.Stops}, not finished {o.Open}, starts after {o.Wait/rooms.Count:F1} s, the pelvis is unclear in {100.0*o.Unclear/o.Frames:F0}% of frames");}
        foreach(var w in why.Take(20))Console.WriteLine("  ! "+w);
        Yes(why.Count==0,"The real model confirms every movement: "+rooms.Count*moves.Count+" sessions");
        Yes(most<.3,$"Nothing is credited on a chair, at most {most:F1} s");
    }
    sealed class DollNote{internal int Stops,Open,Frames,Unclear;internal double Wait;}
}
}
#endif
