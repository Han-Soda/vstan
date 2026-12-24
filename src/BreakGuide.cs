using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Automation;
using System.Windows.Threading;
using static Vstan.Lang;
using static Vstan.Ui;
namespace Vstan {
internal sealed class Deck {
    internal Action Quit,Retry,Swap,Pain,Pause,Later,Parts;
    internal Action<int> Jump;             // only the example can be rewound
}
// A small still picture of an exercise, cut close to the figure.
internal sealed class Thumb : Viewbox {
    readonly Coach figure=new Coach{Plain=true};
    readonly Canvas frame=new Canvas{ClipToBounds=true,IsHitTestVisible=false};
    internal Thumb(){Stretch=Stretch.Uniform;frame.Children.Add(figure);Child=frame;}
    internal void Show(Exercise e,bool slow=false){
        frame.Width=e.Floor?456:300;frame.Height=e.Floor?230:400;
        Canvas.SetLeft(figure,e.Floor?-12:-90);Canvas.SetTop(figure,e.Floor?-146:-14);
        OverlayPanel.Pose(figure,e,slow);
    }
}
// Used by live breaks, camera checks and the camera-free, seekable example.
internal sealed class OverlayPanel {
    internal readonly FrameworkElement View;
    internal readonly TextBlock Head,Time,Result,Desc,Signal,Label,Next,NextLabel,Foot,Unit,Count,Title;
    internal readonly Border Dot;
    internal readonly Button Retry,Quit,Pause,Swap,Pain,Later,Parts;
    internal readonly Coach Art=new Coach();
    readonly Thumb mini=new Thumb();
    readonly StackPanel plan;
    readonly FrameworkElement count,nextTile;
    readonly Grid timeline=new Grid();
    readonly List<Block> drawn=new List<Block>();
    readonly List<Border> fills=new List<Border>(),tracks=new List<Border>();
    readonly List<TextBlock> names=new List<TextBlock>();
    internal readonly List<Button> Jumps=new List<Button>();
    readonly bool tall,example;
    readonly Deck deck;
    internal string Hint="";               // why there is no video, shown for a moment
    double hintEnd=-1;
    double bar;
    const string Mist="#C9DCF3",Quiet="#A2BAD5",Track="#394F6A",Sun="#FFD49B",Button="#304866",Line="#4A6281";
    internal OverlayPanel(Session s,Deck d,bool withVideo){
        deck=d;tall=withVideo;example=d.Jump!=null;
        double w=1120;
        Title=T(s.Title,tall?21:18,Mist);
        var brand=R(Picture.Show(-1,tall?46:43),T(Tr("Vstan"),tall?25:23,White,true).Gap(l:7),Box(null,Line,0,0).W(1).H(21).Gap(18,0,18),Title);
        Signal=T("",tall?17.5:16,Mist,true);Dot=Ui.Dot("#9FB3FF",9);
        Time=Num("",tall?56:42,White);
        var total=R(T(Tr("Time left"),tall?18:17,Mist).Gap(r:12),Time);
        var status=R(Dot.Gap(r:9),Signal);
        var top=Between(brand,status);

        Label=T("",tall?20:18,Lime,true);Head=T("",tall?50:46,White,true);Desc=T("",tall?25:23,"#D8E6FA");
        Result=Num("",tall?112:88,Lime);Unit=T(Tr("sec"),tall?32:29,Lime,true);
        Count=T("",tall?21:18,White,true);
        NextLabel=T("",tall?17:15.5,Quiet,true);Next=T("",tall?25:20,White,true);
        nextTile=Box(mini,"#223D5D",tall?7:5,14).W(tall?116:84).H(tall?104:70);
        var words=V(NextLabel,Next.Gap(t:3)).W(tall?520:620);words.VerticalAlignment=VerticalAlignment.Center;
        var next=R(nextTile.Gap(r:16),words);
        Retry=Act(Tr("Turn the camera on again"),()=>deck.Retry?.Invoke(),Lime,Dark,19,12,17).Align();Retry.Visibility=Visibility.Collapsed;
        Later=Act(Tr("Put off the session"),()=>deck.Later?.Invoke(),Button,White,15,10,15);
        Parts=Act(Tr("Do it in parts today"),()=>deck.Parts?.Invoke(),Button,White,15,10,15);
        plan=R(Later,Parts.Gap(l:9));plan.Visibility=Visibility.Collapsed;
        count=R(Result,Unit.Gap(9,tall?42:32),Count.Gap(26,tall?44:33));
        // The height of the description is fixed, so the big number does not jump between movements.
        var text=V(Label,Head.Gap(t:tall?7:5),Desc.Gap(t:tall?12:8).H(tall?138:92),Overlay(count,Retry).Gap(t:6),plan.Gap(t:tall?14:8));
        text.VerticalAlignment=VerticalAlignment.Center;Desc.VerticalAlignment=VerticalAlignment.Top;
        double aw=tall?592:437;
        var art=new Viewbox{Child=Art,Stretch=Stretch.Uniform,Width=aw,Height=aw*Coach.H0/Coach.W0};
        var hero=Split(text.Gap(l:tall?6:13),art,0,aw,tall?22:25);hero.VerticalAlignment=VerticalAlignment.Center;

        Quit=Act("",()=>deck.Quit?.Invoke(),Button,White,18,12,16);
        Pain=Act(Tr("It hurts, stop"),()=>deck.Pain?.Invoke(),"#4B3245","#FFBCC4",16,12,16);
        Swap=Act("",()=>deck.Swap?.Invoke(),Button,White,16,12,16);
        Pause=Act(Tr("Pause"),()=>deck.Pause?.Invoke(),Lime,Dark,15,12,16).W(137);
        Foot=T("",tall?16:15.5,Mist);
        var buttons=R(Pause,Swap.Gap(l:9),Pain.Gap(l:9),Quit.Gap(l:9));
        var footer=V(timeline,Between(Foot,buttons,20).Gap(8,tall?18:16,8));
        var layout=new DockPanel{Width=w,Height=tall?916:650,LastChildFill=true};
        top.Margin=new Thickness(4,0,8,0);
        DockPanel.SetDock(top,Dock.Top);layout.Children.Add(top);
        DockPanel.SetDock(footer,Dock.Bottom);layout.Children.Add(footer);
        var strip=Box(Between(next,total,20),"#1B3049",0,20);strip.Padding=tall?new Thickness(14,12,26,12):new Thickness(10,8,22,8);
        strip.Margin=new Thickness(8,0,8,tall?24:15);
        DockPanel.SetDock(strip,Dock.Bottom);layout.Children.Add(strip);
        layout.Children.Add(hero);
        View=Box(new Viewbox{Child=layout,Stretch=Stretch.Uniform},Dark,tall?18:27,0);
    }
    // Blocks can change during a session: a movement was replaced or a part of the plan was moved.
    void Draw(Session s){
        if(drawn.Count==s.Blocks.Count && drawn.SequenceEqual(s.Blocks))return;
        drawn.Clear();drawn.AddRange(s.Blocks);fills.Clear();tracks.Clear();names.Clear();Jumps.Clear();
        timeline.Children.Clear();timeline.ColumnDefinitions.Clear();
        int n=drawn.Count;double gap=example?0:16;bar=(1104-gap*(n-1))/n-(example?16:0);
        for(int i=0;i<n;i++){
            int k=i;var b=drawn[i];
            timeline.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});
            var fill=Box(null,b.Camera||example?Lime:"#8FD9FF",0,8).W(0).H(8).Align();fills.Add(fill);
            var track=Box(fill,Track,0,8).W(bar).H(8).Align();tracks.Add(track);
            var name=T(b.Short,tall?16:15.5,Mist,true);name.TextTrimming=TextTrimming.CharacterEllipsis;name.TextWrapping=TextWrapping.NoWrap;name.MaxWidth=bar;names.Add(name);
            UIElement cell;
            if(example){
                var j=Act(V(track,name.Gap(t:8)).W(bar),()=>deck.Jump(k),Trans,White,8,8);
                AutomationProperties.SetName(j,(k+1)+". "+b.Name);j.ToolTip=Tr("Show this movement");Jumps.Add(j);cell=j;
            }else cell=V(track,name.Gap(t:8)).Gap(i==0?8:gap/2,4,i==n-1?8:gap/2,2);
            Grid.SetColumn(cell,i);timeline.Children.Add(cell);
        }
    }
    static string Clean(string s){s=(s??"").TrimEnd('.');return s.Length>0 && !s.EndsWith("…")?s+".":s;}
    internal void Update(Flow f,string problem){
        if(f.Finished)return;
        Draw(f.S);
        var now=f.Now;var step=f.Step;bool test=f.S.Kind==Kind.Test,single=test&&f.S.Blocks.Count==1;
        // A single unclear frame does not change the text, only a lost position does.
        bool error=!string.IsNullOrEmpty(problem),active=example||!error&&(f.Timer?f.Active:f.Confirmed),timed=f.Timer,started=f.Earned+f.TimerSeconds>.001;
        string highlight=example?"#B6C7FF":error||!active?Sun:timed?"#8FD9FF":Lime;
        Title.Text=f.S.Title;
        Signal.Text=example?Tr("Without the camera"):error?Tr("Camera is off"):timed?f.Paused?Tr("Camera is off  ·  paused"):Tr("Camera is off  ·  timer is running"):f.Confirmed?Tr("In the picture  ·  processed on this PC"):Tr("Position check on this PC");
        Dot.Background=B(highlight);Label.Foreground=B(highlight);
        int n=f.Index+1,all=f.S.Blocks.Count;
        Label.Text=error?Tr("Camera is off"):f.Paused?Tr("Pause"):example?Tr("Preview  ·  {0} of {1}",n,all):
            !active?(started?Tr("The break is paused"):Tr("Get ready|label")):
            single?Tr("Position recognised"):timed&&step.Prepare?Tr("Get ready  ·  {0}",now.Name):now.Ex.Timer?now.Name:Tr("Movement {0} of {1}",n,all);
        bool waiting=!active && !error && !f.Paused;
        Head.Text=error?Tr("The countdown has stopped"):waiting?(started?Tr("Stand up to continue"):Tr("Time to stand up")):single?Tr("Stay on your feet"):step.Title;
        // Long names stay on one line in the narrower layout next to the video.
        Head.FontSize=tall?Math.Max(37,Math.Min(50,880d/Math.Max(1,Head.Text.Length))):Head.Text.Length>24?38:46;Head.LineHeight=Math.Ceiling(Head.FontSize*1.2);
        Desc.Text=error?problem:waiting?Clean(f.Proof?.Message)+"\n"+Tr("Your shoulders and hips have to be visible together."):
            single?Tr("You can march lightly in place. Face the camera."):step.Tip;
        Retry.Visibility=error?Visibility.Visible:Visibility.Collapsed;
        count.Visibility=error?Visibility.Hidden:Visibility.Visible;
        // Two-sided movements and floor exercises show the time of the current side or hold.
        double left=now.Ex.Timer||now.Ex.Sides?step.Seconds-f.In:now.Seconds-f.BlockIn;
        Result.Text=Math.Max(0,(int)Math.Ceiling(left-.000001)).ToString();
        Result.Foreground=Unit.Foreground=B(active&&!f.Paused?timed&&!example?"#A5E1FF":Lime:White);
        Count.Text=step.Count;Count.Visibility=step.Count.Length>0&&(active||f.Paused)?Visibility.Visible:Visibility.Collapsed;
        Time.Text=MM(Math.Max(0,f.Left-.000001));
        var next=f.Next;bool closing=test&&next==null;
        NextLabel.Text=closing?Tr("After the test"):waiting?started?Tr("Now"):Tr("First"):next==null?Tr("Afterwards"):Tr("Next");
        var shown=closing?null:waiting?now:next;
        Next.Text=closing?Tr("No entry in the diary"):shown==null?example?Tr("End of the preview"):f.S.Kind==Kind.Walk?Tr("An entry in the diary"):Tr("Back to work"):
            shown.Name+"  ·  "+Tr("{0} s",Math.Round(shown.Counted));
        nextTile.Visibility=shown==null||error?Visibility.Collapsed:Visibility.Visible;
        if(shown!=null)mini.Show(shown.Ex,shown.Slow);
        // The reason never hides the note about the floor, and after a moment the easier variant returns.
        bool note=Hint.Length>0 && !error && !waiting && !(timed&&step.Prepare);
        if(note){double at=f.S.Seconds-f.Left;if(hintEnd<0)hintEnd=at+14;else if(at>hintEnd){Hint="";note=false;}}
        Foot.Text=note?Hint:example?Tr("Choose a movement on the bar above. The work timer and the diary will not change."):
            test?Tr("The test does not change your statistics. If the pain gets worse, stop."):
            error?Tr("The seconds are kept until you leave the break."):
            f.S.Kind==Kind.Walk?Tr("The timer runs by itself. Stop if the pain gets worse."):
            timed&&step.Prepare?Tr("The timer does not check technique. Don’t push through pain to keep up."):
            waiting?Tr("Stand facing the camera. If it hurts, end the break."):
            now.Slow?Tr("Keep facing the camera. Stop if the pain gets worse."):Tr("Easier: {0}",now.Ex.Easier);
        bool offer=!example && f.S.Kind==Kind.Plan && f.Camera && f.S.Blocks.Skip(f.Index).Any(b=>!b.Camera);
        plan.Visibility=offer?Visibility.Visible:Visibility.Collapsed;
        Parts.Visibility=offer && !f.S.Part && f.S.Blocks.Count(b=>!b.Camera)>1?Visibility.Visible:Visibility.Collapsed;
        Quit.Content=(example?Tr("Close"):test?Tr("Stop the test"):Tr("Emergency exit"))+"   ·   Esc";
        Swap.Content=timed?Tr("Skip"):Tr("Replace");
        Swap.ToolTip=timed?Tr("Skip this exercise and go on"):Tr("Replace this movement with easy steps");
        Pain.Visibility=example||test?Visibility.Collapsed:Visibility.Visible;
        Swap.Visibility=example||test||f.S.Kind==Kind.Walk?Visibility.Collapsed:Visibility.Visible;
        Pause.Visibility=example||timed?Visibility.Visible:Visibility.Collapsed;Pause.Content=f.Paused?Tr("Continue"):Tr("Pause");
        for(int i=0;i<drawn.Count;i++){
            double done=i<f.Index?1:i>f.Index?0:Math.Max(0,Math.Min(1,f.BlockIn/Math.Max(.1,drawn[i].Seconds)));
            fills[i].Width=bar*done;names[i].Foreground=B(i==f.Index?highlight:i>f.Index?Mist:Quiet);tracks[i].Background=B(i==f.Index?"#5A768B":Track);
        }
        if(f.Paused&&!error || active&&!single)Animate(f,0);
        else Art.Show(Motion.Ready,0);
    }
    // Shows the most characteristic moment of a movement.
    internal static void Pose(Coach c,Exercise e,bool slow=false){
        double p=e.Period;
        double t=e.Motion==Motion.March||e.Motion==Motion.Stride?(slow?2:p)*.25:e.Motion==Motion.Shoulders||e.Motion==Motion.Sway||e.Motion==Motion.Rock?p*.25:
            e.Motion==Motion.Reach?2.7:e.Motion==Motion.SideStep?1:e.Motion==Motion.Breath?4:e.Motion==Motion.Balance?2:p*.45;
        c.Show(e.Motion,t,slow,e.Sides?e.Motion==Motion.HipBack||e.Motion==Motion.HipOpen||e.Motion==Motion.Dog||e.Motion==Motion.Curl||e.Motion==Motion.Side?1:-1:0,e.Timer?.96:-1);
    }
    internal void Animate(Flow f,double lead){
        if(f.Finished)return;
        var st=f.Step;double t=Math.Min(st.Seconds-.00001,f.In+lead);
        Art.Show(f.Now.Ex.Motion,Math.Max(0,t)*st.Speed,f.Now.Slow,st.Side,f.Now.Ex.Timer?st.Extent(t):-1,st.From>st.To);
    }
}
// One monitor: the training panel and, on the main one, a column with the video.
internal sealed class Wall {
    internal Window Win;
    internal OverlayPanel Panel;
    internal bool Main;
    internal FeedHost Host;
    internal Border Column;
    internal TextBlock Status,Service;
    // WPF keeps a native child window until it is released explicitly.
    internal void Release(){var h=Host;Host=null;Column=null;try{h?.Dispose();}catch{}}
}

internal sealed partial class Shell {
    readonly DispatcherTimer motionTimer=new DispatcherTimer(DispatcherPriority.Background){Interval=TimeSpan.FromMilliseconds(33)};
    Wall sample;
    Flow sampleFlow;
    double sampleStamp,paintedAt;
    void SetupMotion(){motionTimer.Tick-=MoveTick;motionTimer.Tick+=MoveTick;}
    Deck LiveDeck()=>new Deck{Quit=()=>EndBreak(false),Retry=RetryCamera,Swap=SwapMove,Pain=()=>EndBreak(false,false,true),Pause=PauseTimer,Later=()=>PostponePlan(false),Parts=()=>PostponePlan(true)};
    Deck SampleDeck()=>new Deck{Quit=DismissSample,Jump=JumpSample,Pause=PauseSample};
    void Compose(Wall v,Session s,bool video){
        v.Release();
        v.Panel=new OverlayPanel(s,sample==v?SampleDeck():LiveDeck(),video);
        if(!video){v.Win.Content=v.Panel.View;return;}
        const double edge=26,under=48;
        v.Host=new FeedHost(24);
        v.Status=CenterText(Tr("Opening {0}…",Feed.Label(state.More.Feed)),19,"#D8E6FA",true);v.Status.MaxWidth=330;v.Status.VerticalAlignment=VerticalAlignment.Center;
        v.Column=Box(Overlay(v.Status,v.Host),"#1B3049",0,24);
        v.Service=T(Feed.Label(state.More.Feed),16,"#C9DCF3",true);v.Service.MaxHeight=44;v.Service.TextTrimming=TextTrimming.CharacterEllipsis;
        Button sound=null;
        sound=Act(state.More.FeedVolume>0?Tr("Mute|volume"):Tr("Unmute"),()=>{
            bool on=state.More.FeedVolume==0;state.More.FeedVolume=on?50:0;feed?.Loud(state.More.FeedVolume);sound.Content=on?Tr("Mute|volume"):Tr("Unmute");Save();
        },"#304866",White,13,8,14.5);
        var bar=Between(v.Service,R(sound,Act(Tr("Next video"),()=>feed?.Next(),"#304866",White,13,8,14.5).Gap(l:8))).Gap(6,12,2);
        var left=V(v.Column,bar).Top();
        var g=new Grid{Background=B(Dark)};
        g.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});g.ColumnDefinitions.Add(new ColumnDefinition());
        g.Children.Add(left);Grid.SetColumn(v.Panel.View,1);g.Children.Add(v.Panel.View);
        g.SizeChanged+=(o,e)=>{
            // Exactly 9:16, as large as the screen allows without squeezing the exercise.
            double h=Math.Max(120,g.ActualHeight-edge*2-under),w=Math.Min(h*9/16,g.ActualWidth*.4);h=w*16/9;
            v.Column.Width=Math.Round(w);v.Column.Height=Math.Round(h);left.Width=v.Column.Width;
            left.Margin=new Thickness(edge,Math.Max(edge,(g.ActualHeight-h-under)/2),0,0);
        };
        v.Win.Content=g;
    }
    void MoveTick(object sender,EventArgs e){
        if(sample!=null){
            double t=Now,delta=t-sampleStamp;sampleStamp=t;
            if(sampleFlow.Paused || locked || sample.Win?.WindowState==WindowState.Minimized)return;
            int before=sampleFlow.Index*100+sampleFlow.Piece;
            if(delta>=0 && delta<.6)sampleFlow.Tick(delta);
            if(sampleFlow.Finished){DismissSample();return;}
            if(t-paintedAt>.12 || before!=sampleFlow.Index*100+sampleFlow.Piece){paintedAt=t;sample.Panel.Update(sampleFlow,"");TendFeed();}
            else sample.Panel.Animate(sampleFlow,0);
            return;
        }
        if(!breaking || !flow.Active || Trial&&session.Blocks.Count==1){motionTimer.Stop();return;}
        // Interpolate the demonstration only. The actual countdown is never extrapolated.
        double lead=flow.Camera?Math.Min(.22,Math.Max(0,Now-lastCapture)):Math.Min(.2,Math.Max(0,Now-last));
        foreach(var p in walls)p.Panel.Animate(flow,lead);
    }
    void JumpSample(int n){
        if(sample==null)return;
        sampleFlow.Jump(n);sampleStamp=paintedAt=Now;
        sample.Panel.Update(sampleFlow,"");motionTimer.Start();
    }
    void PauseSample(){
        if(sample==null)return;
        sampleFlow.Paused=!sampleFlow.Paused;sampleStamp=Now;sample.Panel.Update(sampleFlow,"");
        if(sampleFlow.Paused)motionTimer.Stop();else motionTimer.Start();
    }
    void DismissSample(){
        if(sample==null)return;
        CloseFeed();
        var old=sample;sample=null;sampleFlow=null;motionTimer.Stop();last=Now;
        if(old.Win!=null && old.Win.IsVisible)old.Win.Close();
        old.Release();
    }
    // An example is drawn at random as well, so it does not give away the next break.
    void PreviewBreak(){PreviewBreak(false);}
    void PreviewBreak(bool video){
        if(Busy)return;
        SetupMotion();
        var s=Planner.Warmup(state,today,chance,DateTime.Now).WithoutCamera();s.Intro="";
        var v=sample=new Wall{Main=true};sampleFlow=new Flow(s);
        var popup=v.Win=Host(Tr("Vstan")+"  •  "+(video?Tr("Video check"):Tr("Example of a warm-up")),Math.Min(SystemParameters.WorkArea.Width-36,video?1340:1188),
                                Math.Min(SystemParameters.WorkArea.Height-42,video?800:740));
        popup.Owner=win;popup.WindowStartupLocation=WindowStartupLocation.CenterOwner;
        popup.Background=B(Dark);popup.MinWidth=Math.Min(680,popup.Width);
        popup.MinHeight=Math.Min(436,popup.Height);
        Compose(v,s,video);
        popup.PreviewKeyDown+=(o,e)=>{
            if(e.Key==Key.Escape){e.Handled=true;DismissSample();}
            else if(e.Key==Key.Space && !(Keyboard.FocusedElement is Button)){e.Handled=true;PauseSample();}
            else if(sampleFlow!=null && (e.Key==Key.Right || e.Key==Key.Left)){
                e.Handled=true;int n=sampleFlow.S.Blocks.Count;JumpSample((sampleFlow.Index+(e.Key==Key.Right?1:n-1))%n);
            }
        };
        popup.Closed+=(o,e)=>{if(sample==v){CloseFeed();sample=null;sampleFlow=null;motionTimer.Stop();last=Now;}v.Release();};
        popup.StateChanged+=(o,e)=>{if(popup.WindowState==WindowState.Minimized)DismissSample();};
        if(video)popup.ContentRendered+=(o,e)=>OpenFeed();
        JumpSample(0);
        popup.ShowDialog();
    }
}
}
