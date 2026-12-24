using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using static Vstan.Lang;
using static Vstan.Ui;
namespace Vstan {
internal sealed partial class Shell {
    string TaskToday(DateTime t){
        int n=state.Index(t);var d=state.Find(t);
        if(d.Practice>0)return Tr("Plan session done");
        if(d.Stopped || d.Morning==2 || d.Level>=4 || d.Sharp||d.Other)return Tr("Easy day");
        if(Plan.Active(n))return Tr("Plan session");
        return n<=2?Tr("Recovery"):Tr("Walking day");
    }
    // When and how the exercises of the plan will appear, without naming the break.
    string PlanHint(){
        var d=day;
        if(d.Practice>0)return Tr("Tomorrow morning, note how your back feels");
        if(d.Stopped || d.Morning==2 || d.Level>=4 || d.Sharp || d.Other)return Tr("Only gentle movements in the breaks");
        if(!Plan.Active(index))return Tr("A calm walk at a comfortable pace");
        if(Planner.Remaining(state,today).Count==0)return Planner.Begun(state,today)?Tr("Part of the session is done, the rest was skipped"):Tr("No plan exercises left for today");
        if(NeedsLog)return state.More.Plan==2?Tr("Note how you feel and start whenever it suits you"):Tr("Note how you feel, and the session will fit into a break");
        if(!Planner.Permitted(state,today))return Tr("Rest today after yesterday’s session");
        if(state.More.Plan==2 && !state.More.Find(today).Parts)return Tr("Start it yourself whenever it suits you");
        if(state.More.Find(today).Later>=Planner.MaxLater)return Tr("Put off for today. You can start it yourself");
        return Planner.Begun(state,today)?Tr("Still to do: {0}",Left()):state.More.Plan==1||state.More.Find(today).Parts?Tr("Comes in parts during the breaks"):Tr("Appears in one of the breaks");
    }
    FrameworkElement TaskLine(string title,string detail,bool done,Action click,string glyph){
        var icon=Box(Sym(done?"\uE73E":glyph,17,done?Green:Blue),done?Mint:Pale,0,10).W(36).H(36);
        var label=V(T(title,15,done?Green:Ink,true),T(detail,12.7,Sub).Gap(t:2));
        var inside=Split(icon,Between(label,Sym("\uE76C",12,Gray)),36,0,11);
        var entry=Act(inside,click,Trans,Ink,5,8);entry.HorizontalContentAlignment=HorizontalAlignment.Stretch;
        return entry;
    }
    FrameworkElement Home(){
        var d=day;bool ready=state.Ready(),enabled=ready&&state.Enabled;
        timeLabel=Num(MM(work.Limit-work.Time),61,White);
        subLabel=T("",16,"#D8E9FC",true);
        timerLine=Box(null,Lime,0,6).H(6).Align();
        var line=Box(timerLine,"#3B4D65",0,6).W(314).Align();
        var controls=R(Act(!ready?Tr("Set up the camera"):enabled?Tr("Stand up now"):Tr("Turn on the timer"),()=>{
            if(!state.Ready())Go(Page.Camera);else if(!state.Enabled)ToggleEnabled();else StartEarly();
        },Lime,Dark,19,11,15));
        if(ready)controls.Children.Add(Act(enabled?Tr("Pause"):Tr("Stand up now"),()=>{if(state.Enabled)ToggleEnabled();else StartEarly();},"#32455F",White,16,11,14).Gap(l:9));
        else controls.Children.Add(Act(Tr("How it works"),()=>OpenTopic(TopicCamera),"#32455F",White,14,11,14).Gap(l:9));
        var countdown=V(R(Dot(Lime,9).Gap(r:9),subLabel),timeLabel.Gap(t:0,b:6),line,
            T(Tr("{0} min of work    /    {1} min of movement, new every time",state.WorkMinutes,state.BreakMinutes),14,"#D1DEEF").Gap(t:10,b:19),controls);
        var hero=Box(Split(countdown,Picture.Show(0,218,true),0,337,8),Dark,24,23);
        var status=Between(T(Tr("Today’s tasks"),19,Ink,true),Badge(Plan.Phase(index),Pale,Blue));
        bool logged=d.Level>=0 && d.Morning>=0;
        var list=V(status.Gap(b:8),
            TaskLine(logged?Tr("Check-in done"):Tr("How is your back today?"),logged?Tr("Worst pain {0}/10   •   {1}",d.Level,d.Morning==2?Tr("worse"):d.Morning==1?Tr("the same"):Tr("better")):Tr("Pain and how you felt on waking"),logged,()=>Go(Page.Journal),"\uE95E"),
            L().Gap(4,1,4,1),
            TaskLine(d.Read?Tr("You’ve read today’s plan"):Tr("Read the plan for the day"),Plan.Review(index)?Tr("Review day. Fill in the diary."):Date(today)+"   •   "+Plan.Phase(index),d.Read,()=>Go(Page.Calendar),"\uE8F1"),
            L().Gap(4,1,4,1),
            TaskLine(TaskToday(today),PlanHint(),Plan.Active(index)?d.Practice>0||d.Walked&&state.Load(today)<0:d.Walked,()=>Go(Page.Moves),"\uE916"),
            L().Gap(4,1,4,1),
            TaskLine(Tr("Workplace"),d.Desk?Tr("Check whether you are still comfortable at the end of the day"):Tr("Support for your back, feet on the floor"),d.Desk,()=>OpenTopic(TopicDesk),"\uE7F8"));
        var t=state.More.Find(today);
        FrameworkElement fact(string name,string value,string color)=>Between(T(name,13.4,Sub),T(value,13.6,color,true)).Gap(t:4);
        var progress=V(Between(T(Tr("Breaks"),18,Ink,true),Sym("\uE823",20,Blue)),R(Num(d.Done.ToString(),40,Ink),T(Tr("completed"),15,Sub).Gap(10,14)),
            fact(Tr("On your feet (camera)"),MM(Standing(today)),Green),fact(Tr("Exercises (timer)"),MM(t.Timer),Ink),fact(Tr("Stopped, not counted"),d.Skipped.ToString(),Ink));
        bool feedOff=state.More.Feed=="off";
        var note=Box(V(T(Tr("Next comes a surprise"),16,Blue,true),
            T(!ready?Tr("Set up the camera so breaks count. You can see an example right now."):feedOff?Tr("Add TikTok or Reels to the warm-up on the “Video” page."):
                Tr("{0} opens next to the warm-up.",Feed.Label(state.More.Feed)),13.8,Ink).Gap(t:4),
            Act(Tr("See an example"),PreviewBreak,White,Blue,13,8,14).Gap(t:10)),Pale,14,14);
        var right=V(Card(progress,15),note.Gap(t:12));
        return V(hero,Split(Card(list,16),right,0,287,16).Gap(t:16));
    }
    FrameworkElement CalendarPage(){
        int n=selected;
        var dt=state.Since().AddDays(n-1);var d=state.Find(dt);
        var days=new UniformGrid{Columns=5,Rows=6};
        for(int i=1;i<=30;i++){
            int t=i;var dayAt=state.Find(state.Since().AddDays(t-1));
            bool done=Plan.Active(i)?dayAt.Practice>0:dayAt.Walked;
            string fill=t==n?Blue:done?Mint:t==index?Pale:Paper;
            string fg=t==n?White:done?Green:t==index?Blue:t>index?Sub:Ink;
            string symbol=done?"\uE73E":Plan.Active(t)?"\uE916":Plan.Review(t)?"\uE823":"";
            var lbl=V(T(i.ToString(),17,fg,true).Ctr(),Sym(symbol,12,fg).Ctr().H(19));
            var btn=Act(lbl,()=>{selected=t;Render();},fill,fg,0,4).Gap(3,3,3,3).H(54);
            if(t==index){btn.BorderThickness=new Thickness(2);btn.BorderBrush=B(t==n?Lime:Blue);}
            btn.ToolTip=Date(state.Since().AddDays(t-1))+" · "+(Plan.Active(t)?Tr("Session"):Tr("Walking"));days.Children.Add(btn);
        }
        var picker=V(Between(T(Tr("Calendar"),18,Ink,true),Quiet(Tr("Today"),()=>{selected=index;Render();})),days.Gap(t:13,b:10),
            R(Sym("\uE916",16,Blue).Gap(r:5),T(Tr("Session"),13,Sub),Sym("\uE823",16,Blue).Gap(l:16,r:5),T(Tr("Review"),13,Sub)),
            T(Tr("No icon means walking and rest. Choose a day to read its tasks."),13,Sub).Gap(t:13));
        bool current=n==index;
        var todo=V(Between(T(Tr("Day {0}",n),23,Ink,true),Badge(Date(dt),Pale,Blue)),
           T(Plan.Phase(n),18,Blue,true).Gap(t:12,b:5),T(Plan.Summary(n),15,Ink),T(Plan.Detail(n),14,Sub).Gap(t:13),
           Banner(Plan.Active(n)?Tr("Training day"):Tr("Day without strength work"),Plan.Active(n)?
           Tr("Go by how you feel in the morning. If you missed a day, don’t double the session."):Tr("Walk at a comfortable pace. No need to push through pain to reach a step count."),Mint,Green).Gap(t:15));
        if(Plan.Review(n))todo.Children.Add(T(Tr("Review day. Write down pain, walking time and sitting time in the diary."),14,Orange,true).Gap(t:12));
        if(n==16||n==19||n==21)todo.Children.Add(Quiet(Tr("How to bring bending back"),()=>OpenTopic(TopicWalk)).Align().Gap(t:12));
        if(current && Plan.Active(n))todo.Children.Add(T(PlanHint()+".",14,Blue,true).Gap(t:12));
        if(current)todo.Children.Add(R(Act(d.Read?Tr("Go to the exercises"):Tr("Got it, go to the exercises"),()=>{day.Read=true;Save();Go(Page.Moves);}),
            Quiet(Tr("Diary"),()=>Go(Page.Journal)).Gap(l:9)).Gap(t:17));
        else if(dt<=today)todo.Children.Add(Quiet(Tr("Open the entry for this day"),()=>{diary=dt;page=Page.Journal;Render();}).Align().Gap(t:16));
        return V(Split(Card(picker).Top(),Card(todo).Top(),350,0,16),
            T(Tr("The dates are approximate. The load goes up only after two comfortable sessions, each with an entry the next morning.")+" "+Tr("Ask a doctor before the first session if you have a diagnosed back condition or osteoporosis, are pregnant, or have had an injury or an operation recently."),13.5,Sub).Gap(t:13));
    }
}
}

