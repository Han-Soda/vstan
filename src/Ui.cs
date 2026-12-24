using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Markup;
using System.Windows.Shapes;
using System.Windows.Automation;
using System.Globalization;
using System.Windows.Documents;
using System.IO;
using System.Windows.Media.Imaging;
using System.Windows.Interop;

namespace Vstan {
internal static class Ui {
    public const string Ink="#18283E",Sub="#54667B",Gray="#758295",Paper="#F3F5F9",Line="#E0E5EF",White="#FFFFFF",
       Dark="#17283F",Blue="#4B52CE",Pale="#EBEDFE",Green="#167663",Mint="#DDF5EA",Lime="#C6F587",
       Orange="#9E4A1A",Cream="#FFF0DB",Red="#AF3543",Rose="#FFEBED",Trans="#00000000";
    static readonly Dictionary<string,SolidColorBrush> cache=new Dictionary<string,SolidColorBrush>();
    public static SolidColorBrush B(string s) {
        if(!cache.TryGetValue(s,out var b)){b=(SolidColorBrush)new BrushConverter().ConvertFromString(s);b.Freeze();cache[s]=b;}
        return b;
    }
    public static void Init(){Application.Current.Resources=(ResourceDictionary)XamlReader.Parse(Assets.Read("theme.xaml"));}
    public static string MM(double seconds){int s=Math.Max(0,(int)Math.Ceiling(seconds));return $"{s/60:00}:{s%60:00}";}
    // "December 24" or "24 December", as the region of the user writes it.
    public static string Date(DateTime d)=>d.ToString(Lang.Culture.DateTimeFormat.MonthDayPattern,Lang.Culture);
    public static string Date(string key)=>DateTime.TryParseExact(key,"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out var d)?Date(d):key;
    public static string Cap(string t)=>t.Length==0?t:t.Substring(0,1).ToUpper(Lang.Culture)+t.Substring(1);
    // For the middle of a sentence. Names like McGill keep their capital letter.
    public static string Small(string t)=>t.Split(' ')[0].Skip(1).Any(char.IsUpper)||t.Length==0?t:t.Substring(0,1).ToLower(Lang.Culture)+t.Substring(1);
    public static TextBlock T(string s,double size=15,string col=Ink,bool bold=false) {
        var t=new TextBlock{Text=s,FontFamily=new FontFamily("Segoe UI"),FontSize=size,Foreground=B(col),
                FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal, TextWrapping=TextWrapping.Wrap,LineHeight=Math.Ceiling(size*1.35),LineStackingStrategy=LineStackingStrategy.BlockLineHeight,
                VerticalAlignment=VerticalAlignment.Center};
        return t;
    }
    public static TextBlock Num(string s,double size=32,string col=Ink){
        var t=T(s,size,col,true);t.FontFamily=new FontFamily("Segoe UI Variable Display, Segoe UI");t.TextWrapping=TextWrapping.NoWrap;
        Typography.SetNumeralAlignment(t,FontNumeralAlignment.Tabular);return t;
    }
    public static TextBlock Sym(string code,double size=18,string col=Sub){
        var s=T(code,size,col);s.FontFamily=new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets");s.TextWrapping=TextWrapping.NoWrap;
        s.TextAlignment=TextAlignment.Center; return s;
    }
    public static T1 Align<T1>(this T1 e,HorizontalAlignment align=HorizontalAlignment.Left)where T1:FrameworkElement {e.HorizontalAlignment=align;return e;}
    public static T1 Ctr<T1>(this T1 e)where T1:FrameworkElement {e.HorizontalAlignment=HorizontalAlignment.Center;return e;}
    public static T1 Top<T1>(this T1 e)where T1:FrameworkElement {e.VerticalAlignment=VerticalAlignment.Top;return e;}
    public static T1 Gap<T1>(this T1 e,double l=0,double t=0,double r=0,double b=0)where T1:FrameworkElement {e.Margin=new Thickness(l,t,r,b);return e;}
    public static T1 W<T1>(this T1 e,double w)where T1:FrameworkElement {e.Width=w;return e;}
    public static T1 H<T1>(this T1 e,double h)where T1:FrameworkElement {e.Height=h;return e;}
    public static StackPanel V(params UIElement[] es){var q=new StackPanel();foreach(var e in es)if(e!=null)q.Children.Add(e);return q;}
    public static StackPanel R(params UIElement[] es){var q=V(es);q.Orientation=Orientation.Horizontal;q.VerticalAlignment=VerticalAlignment.Center;return q;}
    public static Grid Overlay(params UIElement[] es){var g=new Grid();foreach(var e in es)if(e!=null)g.Children.Add(e);return g;}
    public static Grid Split(UIElement one,UIElement two,double left=0,double right=0,double gap=14){
        var g=new Grid();
        GridLength len(double v)=>v==-1?GridLength.Auto:v<=0?new GridLength(v==0?1:-v,GridUnitType.Star):new GridLength(v);
        g.ColumnDefinitions.Add(new ColumnDefinition{Width=len(left)});
        g.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(gap)});
        g.ColumnDefinitions.Add(new ColumnDefinition{Width=len(right)});
        g.Children.Add(one);Grid.SetColumn(two,2);g.Children.Add(two);
        return g;
    }
    public static Grid Between(UIElement first,UIElement last,double gap=12)=>Split(first,last,0,-1,gap);
    public static Border Box(UIElement child,string color=White,double pad=18,double radius=17,string stroke=null){
        return new Border{Child=child,CornerRadius=new CornerRadius(radius),Padding=new Thickness(pad),Background=B(color),
           BorderBrush=stroke!=null?B(stroke):null,BorderThickness=new Thickness(stroke==null?0:1)};
    }
    public static Border Card(UIElement child,double pad=18)=>Box(child,White,pad,18,Line);
    public static Border Badge(string s,string fill=Mint,string color=Green){
        var b=Box(T(s,12.5,color,true),fill,0,20);b.Padding=new Thickness(10,4,10,5);b.VerticalAlignment=VerticalAlignment.Center;return b.Align();
    }
    public static Border Dot(string color,double n=8)=>Box(null,color,0,20).W(n).H(n);
    public static Button Act(object o,Action click,string fill=Blue,string color=White,double x=16,double y=10,double font=14){
        var b=new Button{Content=o,Background=B(fill),Foreground=B(color),Padding=new Thickness(x,y,x,y),FontSize=font,
                  VerticalAlignment=VerticalAlignment.Center};
        b.Click+=(s,e)=>{e.Handled=true;click();};
        if(o is string str)AutomationProperties.SetName(b,str);
        return b;
    }
    public static Button Quiet(string title,Action click)=>Act(title,click,Pale,Blue,14,9);
    public static Button Choice(string title,bool active,Action click)=>Act(title,click,active?Blue:Paper,active?White:Sub,15,9);
    public static Border Banner(string heading,string s,string bg=Pale,string col=Blue){
        var box=Box(V(T(heading,15,col,true),T(s,14,Ink).Gap(t:4)),bg,14,12);return box;
    }
    public static Border L()=>Box(null,Line,0,0).H(1);
    public static Window Host(string title,double width,double height){
        return new Window{Title=title,Width=width,Height=height,FontFamily=new FontFamily("Segoe UI"),Background=B(Paper),
            WindowStartupLocation=WindowStartupLocation.CenterScreen,UseLayoutRounding=true,SnapsToDevicePixels=true,ShowInTaskbar=true};
    }
    public static TextBlock CenterText(string t,double size,string color,bool bold=false){var tb=T(t,size,color,bold);tb.TextAlignment=TextAlignment.Center;return tb;}
}
}

