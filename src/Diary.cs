using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using Microsoft.Win32;
using static Vstan.Lang;
using static Vstan.Ui;
namespace Vstan {
internal sealed partial class Shell {
    Button Flag(string name,bool check,Action toggle,string activeFill=Mint,string activeColor=Green){
        var b=Act(R(Sym(check?"\uE73E":"\uE739",16,check?activeColor:Sub).Gap(r:8),T(name,14,check?activeColor:Ink,check)),
                  toggle,check?activeFill:Paper,Ink,12,10);
        b.HorizontalContentAlignment=HorizontalAlignment.Left;return b;
    }
    FrameworkElement Journal(){
        var when=diary;
        var d=state.Get(when);
        void Change(Action a){a();Save();Render();}
        Button DayMove(int n){
            var b=Act(n<0?"‹":"›",()=>{diary=when.AddDays(n);Render();},Paper,Ink,14,4,20);
            b.IsEnabled=when.AddDays(n)>=state.Since() && when.AddDays(n)<=today;return b;
        }
        var pain=new UniformGrid{Columns=11,Rows=1};
        for(int i=0;i<11;i++){
            int n=i;var high=n>=4;
            pain.Children.Add(Act(i.ToString(),()=>Change(()=>d.Level=n),d.Level==n?high?Red:Blue:high?Rose:Paper,
                    d.Level==n?White:high?Red:Sub,1,9,15).Gap(1,0,1,0));
        }
        TextBox Number(int value,Action<int> change){
            var box=new TextBox{Text=value>=0?value.ToString():"",MaxLength=3,Height=38,ToolTip=Tr("Minutes from 0 to 999")};
            box.TextChanged+=(s,e)=>{if(int.TryParse(box.Text,out var minutes)&&minutes>=0){change(minutes);Save();}
                else {change(-1);Save();}box.Background=B(Paper);};
            box.PreviewTextInput+=(s,e)=>e.Handled=!e.Text.All(c=>c>='0'&&c<='9');
            DataObject.AddPastingHandler(box,(s,e)=>{if(!(e.DataObject.GetData(DataFormats.Text) is string v) || !v.All(c=>c>='0'&&c<='9'))e.CancelCommand();});
            return box;
        }
        var walk=Number(d.Walk,n=>d.Walk=n);var seat=Number(d.Seat,n=>d.Seat=n);
        var note=new TextBox{Text=d.Note??"",Height=68,AcceptsReturn=true,MaxLength=600,TextWrapping=TextWrapping.Wrap,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
        note.TextChanged+=(s,e)=>{d.Note=note.Text;Save();};
        var feel=R();
        for(int i=0;i<3;i++){int v=i;feel.Children.Add(Choice(new[]{Tr("Better"),Tr("The same"),Tr("Worse")}[i],d.Morning==i,()=>Change(()=>d.Morning=v)).Gap(r:7));}
        var form=V(Between(R(DayMove(-1),T(when==today?Tr("Today, {0}",Date(when)):Date(when),17,Ink,true).Gap(12,0,12),DayMove(1)),Badge(Tr("Saved automatically"))),
            T(Tr("How did your lower back feel when you woke up?"),15,Ink,true).Gap(t:15,b:8),feel,
            T(Tr("Worst pain of the day"),15,Ink,true).Gap(t:13,b:8),pain,
            Between(T(Tr("No pain"),12.5,Sub),T(Tr("Worst possible"),12.5,Sub)).Gap(t:4),
            Flag(Tr("Sharp pain when I move, or it shoots into the leg"),d.Sharp,()=>Change(()=>d.Sharp=!d.Sharp),Rose,Red).Gap(t:11),
            Flag(Tr("I did heavy physical work today"),d.Other,()=>Change(()=>d.Other=!d.Other),Cream,Orange).Gap(t:6),
            Split(V(T(Tr("Walking, min"),13.5,Sub).Gap(b:5),walk),V(T(Tr("Longest sitting, min"),13.5,Sub).Gap(b:5),seat)).Gap(t:11),
            T(Tr("What helped, or what caused the pain?"),13.6,Sub).Gap(t:10,b:4),note);
        var cols=new UniformGrid{Columns=7,Rows=1,Height=122};
        for(int i=-6;i<=0;i++){
            var dt=when.AddDays(i);int l=state.Find(dt).Level;
            var col=V(T(l>=0?l.ToString():"·",12.5,Sub,true).Ctr(),Box(null,l<0?Line:l>=4?"#F0938C":"#62BBA1",0,6).W(19).H(l<0?2:6+7*l).Gap(t:4,b:5),T(dt.ToString("dd",Culture),12.5,Sub).Ctr());
            col.VerticalAlignment=VerticalAlignment.Bottom;cols.Children.Add(col);
        }
        var history=V(T(Tr("Last 7 days"),18,Ink,true),T(Tr("Worst pain"),13,Sub).Gap(t:4),cols.Gap(t:4,b:10),L(),
            T(when==today?Tr("Today, {0}",Date(when)):Date(when),13,Sub).Gap(t:9),
            Between(T(Tr("Breaks"),14,Sub),T(d.Done.ToString(),15,Green,true)).Gap(t:6),
            Between(T(Tr("On your feet (camera)"),14,Sub),T(MM(Standing(when)),15,Green,true)).Gap(t:6),
            Between(T(Tr("Exercises (timer)"),14,Sub),T(MM(state.More.Find(when).Timer),15,Ink,true)).Gap(t:6),
            Between(T(Tr("Not counted"),14,Sub),T(d.Skipped.ToString(),15,Ink,true)).Gap(t:6),
            T(d.Practice>0?Tr("Session done"):d.Stopped?Tr("Stopped because of pain"):state.More.Find(when).Blocks.Count>0?Tr("Part of the session done"):d.Walked?Tr("Walk done"):Tr("No session yet"),14,Sub,true).Gap(t:10));
        var advice=V(T(Plan.Prompt(d),14.5,Ink,true),
                T(d.Sharp?Tr("If this is a new pain in the leg, contact a doctor. If there is numbness or weakness, open the help page."):Tr("Note the walking and sitting time of an ordinary day. Don’t provoke the pain to test it."),13.5,Sub).Gap(t:8),
                Act(d.Sharp?Tr("When to get help"):Tr("Today’s session"),()=>{if(d.Sharp)OpenTopic(TopicHelp);else Go(Page.Moves);},d.Sharp?Rose:Blue,d.Sharp?Red:White).Gap(t:13));
        return Split(Card(form).Top(),V(Card(history),Card(advice).Gap(t:12)),0,289,16);
    }
    double Standing(DateTime when)=>state.More.Find(when).Camera;
    const string StartupPath=@"Software\Microsoft\Windows\CurrentVersion\Run";
    string StartupValue=>"\""+System.Reflection.Assembly.GetExecutingAssembly().Location+"\" --tray";
    bool StartupOn(){try{using(var r=Registry.CurrentUser.OpenSubKey(StartupPath))return (string)r?.GetValue("VstanApp")==StartupValue;}catch{return false;}}
    void SetStartup(){
        try{
            bool active=StartupOn();
            using(var key=Registry.CurrentUser.CreateSubKey(StartupPath)){
                if(active)key.DeleteValue("VstanApp",false);else key.SetValue("VstanApp",StartupValue);
            }
            Render();Notify(active?Tr("Autostart is off."):Tr("Vstan will start when you sign in to Windows."));
        }catch{Notify(Tr("Windows did not allow changing the autostart."));}
    }
    void ChangeDate(){
        var box=new DatePicker{SelectedDate=state.Since(),DisplayDateEnd=today,FirstDayOfWeek=Culture.DateTimeFormat.FirstDayOfWeek,
            Language=System.Windows.Markup.XmlLanguage.GetLanguage(Culture.IetfLanguageTag),FontSize=17,Height=34};
        var pop=Host(Tr("First day"),430,262);pop.Owner=win;pop.ResizeMode=ResizeMode.NoResize;pop.WindowStartupLocation=WindowStartupLocation.CenterOwner;
        pop.Content=Box(V(T(Tr("When did you start the plan?"),19,Ink,true),T(Tr("The entries keep their original dates."),14,Sub).Gap(t:7,b:14),box,
           R(Act(Tr("Apply"),()=>{if(box.SelectedDate!=null && box.SelectedDate<=today){
            state.Start=Store.Key(box.SelectedDate.Value);Save();pop.Close();Render();}}),Quiet(Tr("Cancel"),()=>pop.Close()).Gap(l:9)).Gap(t:16)),White,23);
        pop.ShowDialog();
    }
    FrameworkElement Settings(){
        var choices=R();
        foreach(var n in new[]{25,30,35,40,45,60})choices.Children.Add(Choice(n+"",state.WorkMinutes==n,()=>{
            state.WorkMinutes=n;work.Limit=n*60;work.Next();reminded=false;Save();Render();}).Gap(r:6));
        var lengths=R();
        foreach(int n in new[]{2,3}) lengths.Children.Add(Choice(Tr("{0} min",n),state.BreakMinutes==n,()=>{state.BreakMinutes=n;Save();Render();}).Gap(r:7));
        var circle=R();string[] ways={Tr("In one break"),Tr("In parts"),Tr("Manual only")};
        for(int i=0;i<3;i++){int n=i;circle.Children.Add(Choice(ways[i],state.More.Plan==n,()=>{state.More.Plan=n;Save();Render();}).Gap(r:7));}
        var languages=new WrapPanel{HorizontalAlignment=HorizontalAlignment.Right}.Gap(b:-7);
        foreach(var p in Lang.All)languages.Children.Add(Choice(p.Value,state.More.Language==p.Key,()=>SetLanguage(p.Key)).Gap(l:7,b:7));
        var main=V(Split(T(Tr("Language"),17,Ink,true),languages,-1,0,12),
            T(Tr("Work interval, min"),17,Ink,true).Gap(t:14),choices.Gap(t:8),
            T(Tr("Changing the interval restarts the countdown. After two minutes without the mouse or keyboard, the countdown freezes."),13.7,Sub).Gap(t:8),
            T(Tr("Length of the break"),17,Ink,true).Gap(t:13),lengths.Gap(t:8),
            T(Tr("The break covers every monitor. The countdown runs while the camera sees you standing. Floor exercises run on a timer. Esc ends the break without counting it."),13.7,Sub).Gap(t:8),
            T(Tr("30-day plan session"),17,Ink,true).Gap(t:13),circle.Gap(t:8),
            T(state.More.Plan==2?Tr("It will not appear by itself. You can start it on the “Exercises” page."):state.More.Plan==1?Tr("One exercise per break, 2–3 minutes, with ordinary warm-ups in between."):
                Tr("On a session day one break lasts 5–7 minutes. You can put it off or split it on the screen."),13.7,Sub).Gap(t:9),
            L().Gap(t:12,b:11),
            Flag(Tr("Voice and timer sounds"),state.Sound,()=>{state.Sound=!state.Sound;Save();Render();}),
            !state.Sound||CanSpeak?null:T(Tr("Windows has no voice for this language, so there is only a beep. You can add one in the Windows settings: Time & language → Speech."),13,Orange).Gap(t:7),
            Flag(Tr("Start when I sign in to Windows"),StartupOn(),SetStartup).Gap(t:9),
            T(Tr("The close button hides the window in the tray. Quit with the button at the bottom left."),13,Sub).Gap(t:10));
        var data=V(T(Tr("Your data"),17,Ink,true),
            T(Tr("The camera is on only during the setup, the tests and the breaks. Its picture is processed in memory, never recorded and never sent anywhere. The microphone is not used."),14,Sub).Gap(t:10),
            T(Tr("The diary and the calibration are protected by your Windows profile."),14,Sub).Gap(t:10),
            T(Tr("The internet is needed only for TikTok or Instagram. Everything else works without it."),14,Sub).Gap(t:10),
            T(@"%LOCALAPPDATA%\VstanApp",13,Blue,true).Gap(t:10),
            L().Gap(t:17,b:14),
            T(Tr("Plan started on {0}",Date(state.Since())),15,Ink,true),Quiet(Tr("Change the date"),ChangeDate).Align().Gap(t:10),
            L().Gap(t:18,b:12),T(Tr("Vstan")+" 2.0  •  Windows x64",13.5,Sub,true),
            T(Tr("MoveNet SinglePose Lightning (Google), ONNX format by Xenova, Apache License 2.0. Video through Microsoft WebView2."),13,Sub).Gap(t:5),
            R(Quiet(Tr("Sources and licences"),()=>OpenTopic(TopicSources)),Quiet("GitHub",()=>{try{Process.Start(Project)?.Dispose();}catch{Notify(Project);}}).Gap(l:9)).Gap(t:12));
        return Split(Card(main).Top(),Card(data).Top(),0,320,16);
    }
}
}

