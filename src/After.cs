using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Threading;
using static Vstan.Lang;
using static Vstan.Ui;
namespace Vstan {
// A small note next to the clock after a break. It never takes the focus and closes by itself.
// This is the moment when the user is back at the keyboard, so short questions are asked here.
internal sealed partial class Shell {
    [System.Runtime.InteropServices.DllImport("user32.dll")]static extern int GetWindowLong(IntPtr h,int index);
    [System.Runtime.InteropServices.DllImport("user32.dll")]static extern int SetWindowLong(IntPtr h,int index,int value);
    Window after;
    DispatcherTimer afterTimer=null;
    double afterUntil;
    Action afterDraw;                         // draws the open window again in another language
    void CloseAfter(){
        afterTimer?.Stop();afterDraw=null;
        var w=after;after=null;w?.Close();
    }
    bool NeedsLog=>day.Morning<0 || day.Level<0;
    void ShowAfter(Session done,Flow run,bool completed,bool pain){
        CloseAfter();
        var t=state.More.Get(today);
        bool ask=completed && NeedsLog && t.Asked<3;
        if(ask){t.Asked++;Save();}
        var questions=refused.Where(e=>!state.More.Off.Contains(e.Id)).Take(2).ToList();
        var body=Box(null,Trans,0,0);
        string answer="";
        void Draw(){body.Child=AfterView(done,run,completed,pain,ask,questions,answer,(said,time)=>{answer=said;afterUntil=Now+time;Draw();});}
        afterDraw=Draw;Draw();
#if !QA
        var card=Box(body,White,18,18,Line);card.Margin=new Thickness(14);
        card.Effect=new DropShadowEffect{BlurRadius=22,ShadowDepth=3,Opacity=.24,Color=Color.FromRgb(20,32,54)};
        var w=after=new Window{Title=Tr("Vstan • After the break"),WindowStyle=WindowStyle.None,AllowsTransparency=true,Background=Brushes.Transparent,ShowActivated=false,
            ShowInTaskbar=false,Topmost=true,ResizeMode=ResizeMode.NoResize,Width=430,SizeToContent=SizeToContent.Height,Content=card,UseLayoutRounding=true,FontFamily=new FontFamily("Segoe UI"),
            WindowStartupLocation=WindowStartupLocation.Manual,Left=SystemParameters.WorkArea.Right-430,Top=SystemParameters.WorkArea.Bottom-260};
        w.SizeChanged+=(s,e)=>w.Top=SystemParameters.WorkArea.Bottom-w.ActualHeight;
        // WS_EX_NOACTIVATE: a click answers the question, the keyboard stays with the working program.
        w.SourceInitialized+=(s,e)=>{var h=new System.Windows.Interop.WindowInteropHelper(w).Handle;SetWindowLong(h,-20,GetWindowLong(h,-20)|0x08000000);};
        bool idle=!ask && questions.Count==0;
        afterUntil=Now+(idle&&completed?9:idle?16:75);
        afterTimer=new DispatcherTimer(DispatcherPriority.Background){Interval=TimeSpan.FromMilliseconds(400)};
        afterTimer.Tick+=(s,e)=>{if(w.IsMouseOver)afterUntil=Math.Max(afterUntil,Now+4);if(Now>afterUntil || locked)CloseAfter();};
        w.Show();afterTimer.Start();
#endif
    }
    FrameworkElement AfterView(Session done,Flow run,bool completed,bool pain,bool ask,List<Exercise> questions,string answer,Action<string,double> say){
        bool noted=Noted(done);
        string title=pain?Tr("Stopped because of pain|break"):completed?noted?Tr("Exercises recorded"):done.Kind==Kind.Walk?Tr("Walk finished"):done.Break?Tr("Break counted"):Tr("Warm-up finished"):noted?Tr("Interrupted, the exercises are recorded"):Tr("Stopped, not counted");
        var v=V(Between(R(Sym(pain?"\uE7BA":completed?"\uE73E":"\uE711",18,pain?Red:completed?Green:Sub).Gap(r:9),T(title,17,pain?Red:Ink,true)),
            Act(Sym("\uE711",12,Sub),CloseAfter,Trans,Sub,8,6)));
        var facts=new List<string>();
        if(run.CameraSeconds+run.Earned>0 && done.HasCamera)facts.Add(Tr("On your feet (camera): {0}",MM(completed?run.CameraSeconds:run.Earned)));
        if(run.TimerSeconds>0)facts.Add(Tr("Exercises (timer): {0}, technique not checked",MM(run.TimerSeconds)));
        if(noted){
            var made=done.Blocks.Where(b=>b.Done&&!b.Skipped&&b.Ex.Timer).Select(b=>Small(b.Ex.Name));
            facts.Add(Tr("Plan: {0}",string.Join(", ",made)));
        }
        if(facts.Count>0)v.Children.Add(T(string.Join("\n",facts),13.8,Sub).Gap(t:5));
        if(pain){
            v.Children.Add(T(Tr("Only gentle movements for the rest of the day. Don’t repeat this movement to test it."),14,Ink).Gap(t:8));
            v.Children.Add(Quiet(Tr("When to get help"),()=>{CloseAfter();ShowHome();OpenTopic(TopicHelp);}).Align().Gap(t:11));
        }else if(!completed && !day.Stopped){
            v.Children.Add(Act(Tr("It hurt"),()=>{day.Stopped=true;Save();if(win!=null&&win.IsVisible)Render();say(Tr("Understood. Only gentle movements for the rest of the day."),6);},Rose,Red,14,9).Align().Gap(t:11));
        }
        foreach(var q in questions.ToArray()){
            var e=q;
            v.Children.Add(L().Gap(t:13,b:11));
            v.Children.Add(T(Tr("Stop suggesting “{0}”?",e.Name),14.5,Ink,true));
            v.Children.Add(R(Act(Tr("Exclude"),()=>{if(e.Extra)state.More.Extra.Remove(e.Id);else if(!state.More.Off.Contains(e.Id))state.More.Off.Add(e.Id);questions.Remove(e);Save();if(win!=null&&win.IsVisible)Render();say(Tr("Excluded. You can bring it back on the “Exercises” page."),7);},Rose,Red,14,8),
                Quiet(Tr("Keep it"),()=>{questions.Remove(e);say("",questions.Count>0||ask&&NeedsLog?60:2);}).Gap(l:8)).Gap(t:9));
        }
        if(ask && NeedsLog){
            v.Children.Add(L().Gap(t:13,b:11));
            v.Children.Add(T(Tr("How did your lower back feel when you woke up?"),14.5,Ink,true));
            var feel=R();
            for(int i=0;i<3;i++){int n=i;feel.Children.Add(Act(new[]{Tr("Better"),Tr("The same"),Tr("Worse")}[i],()=>{day.Morning=n;Answered(say);},day.Morning==n?Blue:Paper,day.Morning==n?White:Sub,13,8).Gap(r:6));}
            v.Children.Add(feel.Gap(t:8));
            v.Children.Add(T(Tr("Worst pain so far today"),14.5,Ink,true).Gap(t:12));
            var pains=new UniformGrid{Columns=11,Rows=1};
            for(int i=0;i<11;i++){int n=i;pains.Children.Add(Act(i.ToString(),()=>{day.Level=n;Answered(say);},day.Level==n?n>=4?Red:Blue:n>=4?Rose:Paper,day.Level==n?White:n>=4?Red:Sub,1,8,14).Gap(1,0,1,0));}
            v.Children.Add(pains.Gap(t:8));
        }
        if(answer.Length>0)v.Children.Add(Box(T(answer,14,Green,true),Mint,11,11).Gap(t:12));
        return v;
    }
    void Answered(Action<string,double> say){
        Save();if(win!=null && win.IsVisible)Render();
        if(NeedsLog){say("",60);return;}
        say(Planner.ToneOf(state,today)==Tone.Gentle?Tr("Noted. Only gentle movements today."):
            state.More.Plan!=2 && Planner.Permitted(state,today)?Tr("Noted. The plan session will appear in one of the breaks."):Tr("Noted. Thank you."),6);
    }
}
}
