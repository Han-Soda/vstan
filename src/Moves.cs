using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using static Vstan.Lang;
using static Vstan.Ui;
namespace Vstan {
internal sealed partial class Shell {
    string chosen="march";
    double demoStart,listOffset;
    Coach demo;
    ScrollViewer list;
    readonly DispatcherTimer demoTimer=new DispatcherTimer(DispatcherPriority.Background){Interval=TimeSpan.FromMilliseconds(33)};
    // The example on the page moves only while the window is in use.
    void DemoTick(object o,EventArgs e){
        if(page!=Page.Moves || demo==null || win==null || !win.IsActive || breaking || sample!=null || locked){demoTimer.Stop();return;}
        ShowDemo(Now-demoStart);
    }
    void ShowDemo(double t){
        var x=Library.Get(chosen);
        int side=!x.Sides?0:(int)(t/(x.Timer?Cycle(x):x.Period*3))%2==0?-1:1;
        demo.Show(x.Motion,t,false,side);
    }
    static double Cycle(Exercise e)=>e.Motion==Motion.Dog?6.4:e.Motion==Motion.Side?7.5:e.Motion==Motion.Curl?9:8;
    bool Used(Exercise e)=>e.Extra?state.More.Extra.Contains(e.Id):!state.More.Off.Contains(e.Id);
    void Toggle(Exercise e){
        var where=e.Extra?state.More.Extra:state.More.Off;
        if(!where.Remove(e.Id))where.Add(e.Id);
        Save();Render();
        bool on=Used(e);
        Notify(!on?Tr("“{0}” will not come up again.",e.Name):e.Plan||e.Extra?Tr("“{0}” is now part of the plan sessions.",e.Name):Tr("“{0}” is back in the warm-ups.",e.Name));
    }
    FrameworkElement MoveRow(Exercise e){
        bool on=Used(e),now=e.Id==chosen;
        var mini=new Thumb();mini.Show(e);
        var tile=Box(mini,Dark,4,11).W(66).H(58);tile.Opacity=on?1:.45;
        string sub=!on?(e.Extra?Tr("Alternative"):Tr("Excluded")):e.Plan?Tr("From the 30-day plan"):e.Timer?Tr("On a timer"):Tr("Confirmed by the camera");
        var text=V(T(e.Name,14.6,on?Ink:Gray,true),T(sub,12.6,on?Sub:Gray).Gap(t:2));
        var b=Act(Split(tile,text,66,0,12),()=>{chosen=e.Id;demoStart=Now;listOffset=list?.VerticalOffset??0;Render();list?.ScrollToVerticalOffset(listOffset);},now?Pale:Trans,Ink,7,6);
        b.HorizontalContentAlignment=HorizontalAlignment.Stretch;return b;
    }
    FrameworkElement MovesPage(){
        int load=state.Load(today);var d=day;
        bool can=Planner.Permitted(state,today),risk=d.Sharp||d.Other||d.Morning==2||d.Level>=4||d.Stopped,begun=Planner.Begun(state,today);
        bool training=Plan.Active(index) && d.Practice==0 && state.Find(today.AddDays(-1)).Practice==0;
        string why=d.Practice>0?Tr("You have already done the plan session. That is enough for today."):risk?Plan.Prompt(d):!training?
            Tr("Today the plan gives you a rest from strength work. Walk as much as feels comfortable."):NeedsLog?Tr("Fill in two short answers. They decide today’s load."):
            !can?Planner.Remaining(state,today).Count==0?Tr("No plan exercises left for today."):Tr("Rest today after yesterday’s session."):begun?Tr("Part of the session is done. Still to do: {0}.",Left()):load==0?
            Tr("A shorter session after a flare-up. Start if you feel back to normal."):state.More.Plan==2||state.More.Find(today).Later>=Planner.MaxLater?Tr("Start if walking and standing up don’t make the pain worse."):
            Tr("The session will appear in one of the breaks. You can also start now if walking and standing up don’t make the pain worse.");
        var plan=can?Planner.Circle(state,today,new Random(1)):null;
        var buttons=R();
        if(can)buttons.Children.Add(Act(Tr("Plan session  •  {0}",MM(plan.Seconds)),()=>StartSession(Planner.Circle(state,today,chance))).Gap(r:8));
        else if(d.Practice==0 && (risk||training&&NeedsLog))buttons.Children.Add(Act(Tr("Go to the check-in"),()=>Go(Page.Journal)).Gap(r:8));
        if(state.Ready())buttons.Children.Add(Quiet(Tr("Warm-up now"),()=>StartSession(Planner.Warmup(state,today,chance,DateTime.Now))).Gap(r:8));
        buttons.Children.Add(Quiet(Tr("Walk  •  5 min"),()=>StartSession(Planner.Walking())).Gap(r:8));
        UIElement walked=d.Walked?(UIElement)Badge(Tr("Walk recorded")):Act(Tr("I’ve already been for a walk"),()=>{d.Walked=true;Save();Render();},Paper,Sub,12,5,13);
        var start=Card(V(Between(T(Tr("Start it yourself"),17,Ink,true),walked),T(why,13.8,Sub).Gap(t:4,b:10),buttons),14);
        var stop=Banner(Tr("If you feel a sharp pain"),Tr("Stop if the pain is sharp, shoots into the leg or reaches 4 out of 10. It should not be worse the next morning."),Cream,Orange);

        var rows=V(T(Tr("Standing"),15,Ink,true).Gap(7,2,0,4));
        foreach(var e in Library.All.Where(e=>!e.Timer))rows.Children.Add(MoveRow(e));
        rows.Children.Add(T(Tr("On the floor and with a chair"),15,Ink,true).Gap(7,13,0,4));
        foreach(var e in Library.All.Where(e=>e.Timer))rows.Children.Add(MoveRow(e));
        list=new ScrollViewer{Content=rows,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Height=418,Padding=new Thickness(0,0,6,0),PanningMode=PanningMode.VerticalOnly};

        var x=Library.Get(chosen);bool used=Used(x);
        demo=new Coach();if(demoStart==0)demoStart=Now;
        ShowDemo(Now-demoStart);
        var stage=Box(new Viewbox{Child=demo,Stretch=Stretch.Uniform,Height=178},Dark,2,14);
        var info=V(stage,Between(T(x.Name,18.5,Ink,true),Badge(x.Where+" · "+(x.Timer?Tr("timer"):Tr("camera")),x.Timer?Cream:Mint,x.Timer?Orange:Green)).Gap(t:12),
            T(x.Tip,14.2,Ink).Gap(t:6),T(Tr("Easier: {0}",x.Easier),13.8,Blue).Gap(t:6),T(x.Why,13.4,Sub).Gap(t:7),
            // Steps replace every other movement, so they always stay available.
            x.Id=="march"?(FrameworkElement)T(Tr("Marching can’t be excluded: it replaces other movements."),13.4,Gray).Gap(t:9):
                Act(x.Extra?used?Tr("Remove this option"):Tr("Add this option to the sessions"):used?Tr("Exclude this exercise"):Tr("Bring this exercise back"),()=>Toggle(x),used?Rose:Blue,used?Red:White,15,9).Align().Gap(t:11));
        demoTimer.Tick-=DemoTick;demoTimer.Tick+=DemoTick;demoTimer.Start();
        return V(Split(start,stop,0,262,13),Split(Card(list,11).Top(),Card(info,14).Top(),0,398,13).Gap(t:12));
    }
    // Names of the plan exercises that remain today.
    string Left()=>string.Join(", ",Planner.Remaining(state,today).Select(k=>Small(Library.Get(Planner.Choice(state,k)).Name)));
}
}
