using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Controls;
using static Vstan.Ui;
namespace Vstan {
// All illustrations scale with the window. No raster assets, network fonts or animation timers.
internal sealed class Picture:FrameworkElement {
    readonly int mode;readonly bool night;
    public Picture(int n,bool dark=false){mode=n;night=dark; Width=n==-1?92:360;Height=n==-1?92:236; IsHitTestVisible=false;}
    public static Viewbox Show(int n,double height,bool dark=false)=>new Viewbox{Height=height,Child=new Picture(n,dark),Stretch=Stretch.Uniform};
    DrawingContext c;
    void Oval(string color,double x,double y,double w,double h){c.DrawEllipse(B(color),null,new Point(x,y),w,h);}
    void Path(string color,string shape)=>c.DrawGeometry(B(color),null,Geometry.Parse(shape));
    void Line(string color,double w,params double[] coords){
        var pen=new Pen(B(color),w){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round,LineJoin=PenLineJoin.Round};
        var g=new StreamGeometry();using(var context=g.Open()){
            context.BeginFigure(new Point(coords[0],coords[1]),false,false);
            for(int i=2;i<coords.Length;i+=2)context.LineTo(new Point(coords[i],coords[i+1]),true,false);
        } c.DrawGeometry(null,pen,g);
    }
    const string skin="#F5AA75",hair="#172944",shadow="#C57F60";
    string shirt=>night?Lime:"#685BDF";
    string fabric=>night?"#8D9FFF":"#243C63";
    string far=>night?"#5F77BC":"#627CA8";
    string feet=>night?"#EBF4FF":Blue;
    void Head(double x,double y,bool right=true,double angle=0,double sc=1){
        c.PushTransform(new TranslateTransform(x,y));c.PushTransform(new ScaleTransform(right?sc:-sc,sc));c.PushTransform(new RotateTransform(angle));
        Oval(skin,0,1,13,16);
        Path(skin,"M 9,0 L 16,5 L 11,7 Z");
        Path(hair,"M -12,9 C -23,-5 -11,-25 3,-17 C 14,-24 23,-6 8,-6 L 1,-6 L 0,1 L -4,1 L -7,10 Z");
        Oval(skin,-4,3,3.8,4.2);Oval(hair,8,1,1.3,1.5);
        Line(hair,1.15,7,9,10,8);
        c.Pop();c.Pop();c.Pop();
    }
    void Star(double x,double y,double s,string clr){
        c.PushTransform(new TranslateTransform(x,y));c.PushTransform(new ScaleTransform(s,s));
        Path(clr,"M 0,-12 Q 1,-1 11,0 Q 1,1 0,12 Q -1,1 -11,0 Q -1,-1 0,-12 Z");
        c.Pop();c.Pop();
    }
    void Sun(){
        Oval(night?"#2D425C":"#E3E5FD",178,121,99,99);
        Oval(night?"#304A63":"#D9DEF9",190,130,79,79);
        Star(277,41,1.1,night?Lime:Blue);Star(289,56,.5,night?"#F4C4A3":"#F59464");
        Star(78,85,.65,night?"#9FB6DB":"#8687E8");
        Line(night?"#506785":"#CBD4EB",2,36,212,324,212);
    }
    void Walker(){
        Sun();
        Path(night?"#345579":"#C0D8E0","M65,210 C25,180 38,135 58,161 C48,105 84,97 83,148 C105,115 123,152 74,209 Z");
        Line(night?"#7297B2":"#7396AA",2,68,211,71,160);
        Line(night?"#7297B2":"#7396AA",2,69,189,56,175);
        Path(night?"#557599":"#B4CCDA","M 52,195 L 87,195 L 83,212 L 56,212 Z");
        Line(shadow,12,190,67,218,87,242,67);
        Line(far,21,172,119,153,167,119,200);Line(feet,12,115,199,131,206);
        Line(fabric,23,176,120,213,147,230,202);Line(feet,12,230,205,251,205);
        Line(skin,14,183,58,186,46);Head(189,32,true,6,.94);
        Path(shirt,"M175,49 Q183,54 193,50 Q207,61 202,72 L194,122 Q166,130 150,117 L159,65 Q162,46 175,49Z");
        Line(skin,12,169,72,144,99,125,94);Line(shirt,19,171,63,156,82);
        Line(night?"#BDCAEA":"#95A3DA",3,105,107,81,107);Line(night?"#BDCAEA":"#95A3DA",3,111,118,97,118);
        Line(night?"#5C7A9C":"#B1B9DE",2.5,288,170,288,97);Line(night?"#5C7A9C":"#B1B9DE",2.5,275,111,288,97,301,111);
    }
    void Seat(){
        Sun();
        Line("#96A5BE",8,35,100,42,155,113,155);Line("#96A5BE",7,46,155,40,208);Line("#96A5BE",7,101,155,107,208);
        Line(far,16,82,141,135,141,131,202);Line(fabric,18,73,141,124,143,118,202);Line(feet,12,119,205,142,205);
        Line(skin,12,100,88,103,71);Head(106,62,true,11,.85);
        Path(shirt,"M 84,75 Q 112,74 112,98 L 91,142 L 63,133 Q 65,107 84,75 Z");
        Line(skin,11,94,93,119,119,145,115);Line(shirt,17,94,89,108,106);
        Line(far,17,262,118,268,163,269,203);Line(feet,11,268,205,289,205);
        Line(fabric,20,252,117,249,159,245,203);Line(feet,11,245,205,265,205);
        Line(skin,13,251,59,253,42);Head(253,32,true,0,.91);
        Path(shirt,"M 235,55 Q247,46 264,53 L 272,117 L232,117 Z");
        Line(skin,12,252,70,260,99,291,78);Line(shirt,19,247,63,253,83);
        Line(feet,4,162,126,205,103);Line(feet,4,190,99,205,103,201,118);
    }
    protected override void OnRender(DrawingContext dc){
        c=dc;
        if(mode==-1){
            c.DrawRoundedRectangle(B("#1A2C44"),null,new Rect(0,0,92,92),25,25);
            Oval(Lime,47,19,8.5,8.5);
            Line(Lime,10,19,31,44,45,73,23);
            Line(Lime,10,46,43,45,56,27,73);
            Line(Lime,10,45,56,61,57,67,75);
        } else if(mode==0)Walker();else Seat();
        c=null;
    }
}
}

