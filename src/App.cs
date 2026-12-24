using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using System.Windows.Media.Imaging;
using System.Windows.Media;
using System.Windows.Threading;
using System.Windows.Input;
using Microsoft.Win32;
using System.Runtime.InteropServices;
using System.Reflection;
using Forms=System.Windows.Forms;
using static Vstan.Lang;
using static Vstan.Ui;
[assembly:AssemblyTitle("Vstan")]
[assembly:AssemblyProduct("Vstan")]
[assembly:AssemblyDescription("Movement breaks that check you really stood up")]
[assembly:AssemblyCopyright("Copyright © 2026 Han-Soda. MIT License.")]
[assembly:AssemblyVersion("2.0.0.0")]
namespace Vstan {
internal static class Program {
#if !QA
    [STAThread]public static void Main(string[] args){WebParts.Attach();Start(args);}
    // A separate method, so the embedded library is attached before anything refers to it.
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    static void Start(string[] args){
        bool first;
        using(var mutex=new Mutex(true,@"Local\VstanApp.Ui.1",out first))
        using(var open=new EventWaitHandle(false,EventResetMode.AutoReset,@"Local\VstanApp.Bring.1")){
            if(!first){open.Set();return;}
            // The Windows ML of Windows 10 cannot read the pose model (ONNX opset 11). Without this the camera would seem to be broken.
            if(Environment.OSVersion.Version.Build<22000){MessageBox.Show("Vstan needs Windows 11. In Windows 10 the camera cannot recognise your position.","Vstan",MessageBoxButton.OK,MessageBoxImage.Information);return;}
            var a=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
            Init();
            var shell=new Shell(new Vault());
            var signal=ThreadPool.RegisterWaitForSingleObject(open,(o,t)=>a.Dispatcher.BeginInvoke(new Action(shell.ShowHome)),null,-1,false);
            a.DispatcherUnhandledException+=(s,e)=>{ e.Handled=true;shell.FailSafe(); };
            shell.Run(args.Contains("--tray"));
            a.Run();
            signal.Unregister(null);
            GC.KeepAlive(shell);
        }
    }
#endif
}
internal enum Page {Home,Calendar,Moves,Journal,Guide,Video,Camera,Options}
internal sealed partial class Shell {
    [StructLayout(LayoutKind.Sequential)]struct LASTINPUT {public uint cbSize;public uint dwTime;}
    [DllImport("user32.dll")]static extern bool GetLastInputInfo(ref LASTINPUT pi);
    static double Idle(){
        var v=new LASTINPUT{cbSize=8};
        return GetLastInputInfo(ref v)?unchecked((uint)Environment.TickCount-v.dwTime)/1000d:0;
    }
    readonly Vault vault;
    Store state;
    DateTime today,diary;
    Day day=>state.Get(today);
    int index=>state.Index(today);
    readonly WorkClock work;
    readonly Stopwatch sw=Stopwatch.StartNew();
    readonly DispatcherTimer timer=new DispatcherTimer(DispatcherPriority.Background);
    double last,previousSave,lastTray,noticeUntil;
    bool locked,quitting,reminded,pausedIdle,sessionSuspended,errorWindow;
    Window win;
    Forms.NotifyIcon tray;
    System.Drawing.Icon appIcon;
    Grid root;
    ScrollViewer scroller;
    Border body,notice;
    TextBlock title,dateLabel,timeLabel,subLabel,mini,footCam;
    Border timerLine;
    StackPanel menu;
    Page page=Page.Home;
    int selected=-1,topic=0;
    readonly ScaleTransform scale=new ScaleTransform();
    static string[] Pages=>new[]{Tr("Today"),Tr("30-day plan"),Tr("Exercises"),Tr("Diary"),Tr("Guide"),Tr("Video"),Tr("Camera"),Tr("Settings")};
    readonly string[] icons={"\uE80F","\uE787","\uE805","\uE9D2","\uE82D","\uE714","\uE722","\uE713"};
    internal Shell(Vault store){
        vault=store; today=DateTime.Today;diary=today;
        state=vault.Read(today);work=new WorkClock(state.Elapsed,state.WorkMinutes);Use(state.More.Language);
        selected=index;
        root=Layout();
    }
    internal void Run(bool hidden){
        win=Host(Tr("Vstan"),Math.Min(1176,SystemParameters.WorkArea.Width-24),Math.Min(814,SystemParameters.WorkArea.Height-20));
        win.MinWidth=Math.Min(850,win.Width);win.MinHeight=Math.Min(590,win.Height);
        win.Content=root;
        win.SizeChanged+=(s,e)=>Resize();
        win.Closing+=(s,e)=>{if(!quitting && !sessionSuspended){ e.Cancel=true;Hide(); }};
        win.StateChanged+=(s,e)=>{if(win.WindowState==WindowState.Minimized){if(setup!=null)StopSetup();win.Hide();}};
        win.PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Escape && setup!=null){StopSetup();e.Handled=true;}};
        win.Activated+=(s,e)=>{if(page==Page.Moves && demo!=null)demoTimer.Start();};
        Application.Current.MainWindow=win;
        using(var f=Assets.Get("app.ico")) appIcon=new System.Drawing.Icon(f,32,32);
        win.Icon=Imaging.CreateBitmapSourceFromHIcon(appIcon.Handle,Int32Rect.Empty,BitmapSizeOptions.FromEmptyOptions());
        tray=new Forms.NotifyIcon{Icon=appIcon,Text=Tr("Vstan"),Visible=true};
        TrayMenu();
        tray.MouseClick+=(s,e)=>{if(e.Button==Forms.MouseButtons.Left)ShowHome();};
        ComponentDispatcher.ThreadPreprocessMessage+=OnKey;
        SystemEvents.SessionSwitch+=OnSwitch;
        SystemEvents.PowerModeChanged+=OnPower;
        SystemEvents.DisplaySettingsChanged+=OnDisplay;
        Application.Current.SessionEnding+=(s,e)=>{sessionSuspended=true;Save();tray.Visible=false;};
        Application.Current.Exit+=(s,e)=>{Save();tray?.Dispose();appIcon?.Dispose();};
        Render();Save();
        if(!hidden || !state.Ready() || !state.Enabled){win.Show();Resize();}
        last=Now;
        timer.Interval=TimeSpan.FromSeconds(1);timer.Tick+=(s,e)=>Tick();timer.Start();
        if(vault.Warning.Length>0)Notify(Tr(vault.Warning));
    }
    void TrayMenu(){
        var ctx=new Forms.ContextMenuStrip();
        ctx.Items.Add(Tr("Open Vstan"),null,(s,e)=>ShowHome());
        ctx.Items.Add(Tr("Take a break now"),null,(s,e)=>StartEarly());
        ctx.Items.Add(Tr("Pause / resume the timer"),null,(s,e)=>ToggleEnabled());
        ctx.Items.Add(new Forms.ToolStripSeparator());
        ctx.Items.Add(Tr("Exit"),null,(s,e)=>Exit());
        tray.ContextMenuStrip=ctx;
    }
    // Everything that was built once is built again. The pages are drawn from scratch anyway.
    internal void SetLanguage(string language){
        state.More.Language=language;Use(language);trialResult="";afterDraw?.Invoke();Save();
        root=Layout();
        if(win!=null){win.Title=Tr("Vstan");win.Content=root;TrayMenu();Resize();}
        Render();
    }
#if QA
    double Now=>sw.Elapsed.TotalSeconds+skew;       // checks move the clock
#else
    double Now=>sw.Elapsed.TotalSeconds;
#endif
    void Resize(){
        if(win==null || win.ActualWidth<100)return;
        var z=Math.Max(.64,Math.Min(1.4,Math.Min((win.ActualWidth-18)/1150.0,(win.ActualHeight-40)/733.0)));
        scale.ScaleX=scale.ScaleY=z;
    }
    internal void ShowHome(){
        if(quitting || win==null)return;
        if(sample!=null){sample.Win?.Activate();return;}
        if(signIn!=null){signIn.Activate();return;}
        if(breaking){Front();return;}
        if(!win.IsVisible)win.Show();
        if(win.WindowState==WindowState.Minimized)win.WindowState=WindowState.Normal;
        win.Activate();
        if(setup==null && page!=Page.Journal)Go(Page.Home);
    }
    void Hide(){
        if(setup!=null)StopSetup();
        win.Hide();
        if(!state.Ready() || !state.Enabled) Balloon(Tr("Vstan is in the tray"),Tr("The timer is off. Click the icon to come back."));
        else Balloon(Tr("Vstan is running"),Tr("Next break in {0}.",MM(work.Limit-work.Time)));
    }
    void Balloon(string name,string msg){try{tray?.ShowBalloonTip(3000,name,msg,Forms.ToolTipIcon.Info);}catch{}}
    void OnSwitch(object o,SessionSwitchEventArgs e){
        if(e.Reason==SessionSwitchReason.SessionLock || e.Reason==SessionSwitchReason.RemoteDisconnect)
            Application.Current.Dispatcher.BeginInvoke(new Action(()=>Suspend(true)));
        if(e.Reason==SessionSwitchReason.SessionUnlock || e.Reason==SessionSwitchReason.RemoteConnect)
            Application.Current.Dispatcher.BeginInvoke(new Action(()=>Suspend(false)));
    }
    // Esc ends a break wherever the keyboard focus is, also in a leftover child window of the video.
    void OnKey(ref MSG m,ref bool handled){
        if(!breaking || m.message!=0x100 || (int)m.wParam!=0x1B)return;
        handled=true;Application.Current.Dispatcher.BeginInvoke(new Action(()=>EndBreak(false)));
    }
    void OnDisplay(object o,EventArgs e){Application.Current.Dispatcher.BeginInvoke(new Action(()=>{if(breaking)Reposition();}));}
    void OnPower(object o,PowerModeChangedEventArgs e){
        if(e.Mode!=PowerModes.StatusChange)Application.Current.Dispatcher.BeginInvoke(new Action(()=>Suspend(e.Mode==PowerModes.Suspend)));
    }
    void Suspend(bool on){
        locked=on;last=Now;
        if(on){
            DismissSample();CloseAfter();signIn?.Close();
            if(setup!=null)StopSetup();
            if(breaking)EndBreak(false,true);
            Save();
        }else {work.Time=Math.Min(work.Time,work.Limit-15);Refresh();if(page==Page.Moves && demo!=null)demoTimer.Start();}
    }
    internal void FailSafe(){
        if(errorWindow || quitting){Exit();return;}
        errorWindow=true;
        try{
            DismissSample();CloseAfter();
            state.Enabled=false;
            if(breaking)EndBreak(false,true);
            if(setup!=null) StopSetup();
            Save(); Go(Page.Home);
            ShowHome();
            MessageBox.Show(Tr("Something went wrong, so the timer is paused. If a break was open, it was not counted. Open the “Camera” page, run a test and turn the timer on again."),Tr("Vstan"),MessageBoxButton.OK,MessageBoxImage.Warning);
        }catch{Exit();}finally{errorWindow=false;}
    }
    void Exit(){
        if(quitting)return;quitting=true;
        DismissSample();CloseAfter();motionTimer.Stop();demoTimer.Stop();
        signIn?.Close();
        timer.Stop(); Save();
        ComponentDispatcher.ThreadPreprocessMessage-=OnKey;
        SystemEvents.SessionSwitch-=OnSwitch;SystemEvents.PowerModeChanged-=OnPower;SystemEvents.DisplaySettingsChanged-=OnDisplay;
        if(tray!=null)tray.Visible=false;
        if(setup!=null)StopSetup(false);
        if(breaking)EndBreak(false);
        Application.Current.Shutdown();
    }
    void Save(){
        state.Latest=KeyOf(today);state.Elapsed=work.Time;
        if(!vault.Save(state)) Notify(Tr(vault.Warning));
    }
    static string KeyOf(DateTime when)=>Store.Key(when);
    void Notify(string msg){
        if(notice==null)return;
        notice.Child=T(msg,14,White,true);notice.Visibility=Visibility.Visible;noticeUntil=Now+4.5;
    }
    void ToggleEnabled(){
        if(sample!=null){sample.Win?.Activate();return;}
        if(!state.Ready()){ShowHome();Go(Page.Camera);return;}
        if(breaking)return;
        state.Enabled=!state.Enabled;last=Now;Save();
        if(win!=null && win.IsVisible)Render();
        else Balloon(Tr("Vstan"),state.Enabled?Tr("The timer is on."):Tr("The timer is paused."));
    }
    void StartEarly(){
        if(sample!=null){sample.Win?.Activate();return;}
        if(breaking){Front();return;}
        if(!state.Ready()){ShowHome();Go(Page.Camera);return;}
        if(setup!=null || signIn!=null){ShowHome();Notify(Tr("Finish the setup first."));return;}
        BeginBreak();
    }
    void Tick(){
        double now=Now,dt=now-last;last=now;
        if(quitting)return;
        timer.Interval=TimeSpan.FromMilliseconds(breaking || setup!=null?150:1000);
        if(noticeUntil>0 && now>noticeUntil){notice.Visibility=Visibility.Collapsed;noticeUntil=0;}
        if(today!=DateTime.Today && !breaking && sample==null && signIn==null && setup==null){
            Save();CloseAfter();today=DateTime.Today;diary=today;work.Next();selected=index;reminded=false;Render();
        }
        if(locked || sample!=null)return;
        if(breaking){BreakTick(dt);return;}
        if(setup!=null) {SetupTick();return;}
        pausedIdle=Idle()>=120;
        if(state.Ready() && state.Enabled && work.Tick(dt,!pausedIdle) && Idle()<15){
            if(signIn==null){BeginBreak();return;}
            AwaitSignIn();
        }
        if(state.Enabled && !reminded && work.Limit-work.Time<=30 && !pausedIdle){
            reminded=true;Balloon(Tr("Time to stand up in 30 seconds"),Tr("Finish what you are doing. The break will appear on every screen."));
        }
        if(state.Enabled && !pausedIdle && now-previousSave>60){Save();previousSave=now;}
        Refresh();
    }
    double signInLeft=-1;
    // A forgotten sign-in window does not cancel the breaks. While it or its second window is in use, the break waits, and
    // for two more minutes after a switch to another program: a code may have to be read there.
    void AwaitSignIn(){
        if(signIn.IsActive || signIn.OwnedWindows.Cast<Window>().Any(w=>w.IsActive))signInLeft=-1;
        else if(signInLeft<0)signInLeft=Now;
        else if(Now-signInLeft>120)signIn.Close();
    }
    void Refresh(){
        string left=MM(work.Limit-work.Time);
        string hint=!state.Ready()?Tr("Camera not set up"):!state.Enabled?Tr("Paused"):pausedIdle?Tr("No activity"):work.Time>=work.Limit?Tr("Time to stand up"):Tr("Until the break");
        if(mini!=null)mini.Text=state.Enabled?hint+"   "+left:hint;
        if(timeLabel!=null){timeLabel.Text=left;subLabel.Text=hint;timerLine.Width=314*Math.Max(0,Math.Min(1,work.Time/work.Limit));}
        if(tray!=null && Now-lastTray>.8){tray.Text=Tr("Vstan")+" • "+hint+(state.Enabled?" "+left:"");lastTray=Now;}
        if(footCam!=null)footCam.Text=setup?.Runner!=null||sensor!=null?Tr("Camera is on"):Tr("Camera is off");
    }
    Grid Layout(){
        var layout=new Grid{Background=B(Paper),LayoutTransform=scale,UseLayoutRounding=true};
        var left=new DockPanel();
        var brand=R(Picture.Show(-1,43),T(Tr("Vstan"),25,Ink,true).Gap(l:11)).Gap(6,5,0,30);
        DockPanel.SetDock(brand,Dock.Top);left.Children.Add(brand);
        footCam=T(Tr("Camera is off"),12.5,Sub);
        var lower=V(L().Gap(b:13),R(Sym("\uE72E",15,Green).Gap(r:7),footCam),
            T(Tr("Your diary stays on this PC"),12,Gray).Gap(22,4),Act(Tr("Exit the app"),Exit,Paper,Sub,10,8,12.5).Gap(t:15)).Gap(5,0,5,3);
        DockPanel.SetDock(lower,Dock.Bottom);left.Children.Add(lower);
        menu=V();left.Children.Add(menu);
        var aside=Box(left,White,16,0,Line);
        title=T("",30,Ink,true);dateLabel=T("",14,Sub);
        mini=T("",13,Blue,true);
        var header=Between(V(dateLabel,title.Gap(t:2)),R(Box(R(Dot(Green).Gap(r:7),mini),White,11,12,Line),
            Act(R(Sym("\uE7BA",15,Red).Gap(r:7),T(Tr("When to get help"),13,Red,true)),()=>OpenTopic(TopicHelp),Rose,Red,12,10).Gap(l:9))).Gap(0,21,0,19);
        body=Box(null,Trans,0,0);
        scroller=new ScrollViewer{Content=body,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,Padding=new Thickness(0,0,5,13),PanningMode=PanningMode.VerticalOnly};
        var main=new DockPanel{Margin=new Thickness(28,0,22,0)};
        DockPanel.SetDock(header,Dock.Top);main.Children.Add(header);main.Children.Add(scroller);
        notice=Box(null,Ink,12,12).Ctr().Gap(0,0,0,20);notice.VerticalAlignment=VerticalAlignment.Bottom;notice.Visibility=Visibility.Collapsed;
        notice.IsHitTestVisible=false;
        layout.Children.Add(Split(aside,main,211,0,0));layout.Children.Add(notice);
        return layout;
    }
    void Go(Page p){
        if(setup!=null && page==Page.Camera && p!=page)StopSetup(false);
        if(p==Page.Calendar)selected=index;
        if(p==Page.Journal)diary=today;
        page=p;Render();scroller.ScrollToTop();
    }
    void Render(){
        timeLabel=null;menu.Children.Clear();var pages=Pages;
        for(int i=0;i<pages.Length;i++){
            int ix=i;bool active=page==(Page)i;
            if(i==5)menu.Children.Add(L().Gap(t:15,b:18));
            var content=R(Sym(icons[i],18,active?Blue:Sub).W(24).Gap(r:10),T(pages[i],14.4,active?Blue:Sub,active));
            var item=Act(content,()=>{if(page!=(Page)ix)Go((Page)ix);else scroller.ScrollToTop();},active?Pale:Trans,Ink,12,12).Gap(b:4);
            item.HorizontalContentAlignment=HorizontalAlignment.Left;
            menu.Children.Add(item);
        }
        dateLabel.Text=Cap(today.ToString("dddd, ",Culture)+Date(today))+"    /    "+(index<=30?Tr("Day {0} of 30",index):Tr("After the plan"));
        title.Text=pages[(int)page];
        if(page!=Page.Moves){demoTimer.Stop();demo=null;list=null;}
        body.Child=page==Page.Home?Home():page==Page.Calendar?CalendarPage():page==Page.Moves?MovesPage():page==Page.Journal?Journal():
                page==Page.Guide?Guide():page==Page.Video?VideoPage():page==Page.Camera?CameraPage():Settings();
        Refresh();
    }
}
}

