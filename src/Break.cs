using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Input;
using System.Windows.Interop;
using Forms=System.Windows.Forms;
using static Vstan.Lang;
using static Vstan.Ui;
namespace Vstan {
internal sealed partial class Shell {
    [DllImport("user32.dll",SetLastError=true)]
    static extern bool SetWindowPos(IntPtr hwnd,IntPtr after,int x,int y,int cx,int cy,uint flags);
    [DllImport("kernel32.dll")]static extern uint SetThreadExecutionState(uint flags);
    const uint SWP_NOACTIVATE=0x0010;
    readonly List<Wall> walls=new List<Wall>();
    readonly Random chance=new Random();
    bool breaking,tearing;
    Session session;
    Flow flow;
    CameraRun sensor;
    double lastCapture,lastSeen,missing=-1,saidMissing,brokenAt;
    bool deserted;                         // nobody came back: the video waits and Windows may turn the screen off
    double pausedAt=-1;                    // a long pause on the floor means the same
    string cameraError="";
    bool trialTracking,trialClean;
    int lostCount;
    string trialResult="",lastLost="";
    int saidBlock=-1,saidPiece=-1,saidLine;
    readonly List<Exercise> refused=new List<Exercise>();
    bool Trial=>session!=null && session.Kind==Kind.Test;

    void BeginBreak(bool test=false,bool inMotion=false){
        if(!state.Ready())return;
        StartSession(test?Planner.Trial(inMotion):Planner.Next(state,today,chance));
    }
    bool Busy=>breaking || sample!=null || locked || setup!=null || signIn!=null || quitting;
    void StartSession(Session next){
        if(Busy || next==null)return;
        CloseAfter();
        if(!state.Ready()){next.WithoutCamera();next.Break=false;}      // a break has to be confirmed by the camera
        feedProblem="";
        breaking=true;session=next;flow=new Flow(next){Closed=Finished};
        saidBlock=saidPiece=-1;saidLine=0;refused.Clear();
        flow.Proof?.Gap(Tr("Connecting to the camera…"));
        lostCount=0;lastLost="";trialTracking=false;missing=-1;saidMissing=0;
        lastCapture=lastSeen=Now;cameraError="";deserted=false;pausedAt=-1;
        KeepScreen(true);SetupMotion();
        // The greeting goes first, also when the timer starts at once.
        Say(next.Intro+(flow.Camera && !Trial?" "+Tr("Take a step back, as in the setup."):""));
        Reposition();last=Now;timer.Interval=TimeSpan.FromMilliseconds(150);
        if(flow.Camera)RetryCamera();
    }
    // A floor session has no input for several minutes. The screen must not go dark or lock.
    static void KeepScreen(bool on){try{SetThreadExecutionState(on?0x80000003u:0x80000000u);}catch{}}
    void Reposition(){
        if(!breaking)return;
        tearing=true;
        CloseFeed(true);
        foreach(var p in walls){p.Win?.Close();p.Release();}
        walls.Clear();tearing=false;
        var screens=Forms.Screen.AllScreens;
        var main=screens.FirstOrDefault(s=>s.DeviceName==state.More.FeedScreen)??screens.FirstOrDefault(s=>s.Primary)??screens[0];
        foreach(var screen in screens){
            var v=new Wall{Main=screen.Equals(main)};walls.Add(v);
            var r=screen.Bounds;
            var w=v.Win=new Window{Topmost=true,WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,
                ShowInTaskbar=screen.Primary,Title=Tr("Vstan • Break"),Background=B(Dark),WindowStartupLocation=WindowStartupLocation.Manual,
                ShowActivated=false,UseLayoutRounding=true,Left=r.X,Top=r.Y,Width=r.Width,Height=r.Height};
            Compose(v,session,v.Main && FeedWanted);
            w.PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Escape){e.Handled=true;EndBreak(false);}};
#if QA
            w.ShowInTaskbar=false;w.Topmost=false;if(!staged)w.Opacity=0;
#endif
            w.Closing+=(s,e)=>{
                if(tearing || !breaking || quitting || sessionSuspended)return;
                e.Cancel=true;w.Dispatcher.BeginInvoke(new Action(()=>EndBreak(false)));
            };
#if QA
            if(staged)w.Left=-Far;
            var handle=new WindowInteropHelper(w).EnsureHandle();if(staged)w.Show();
            SetWindowPos(handle,IntPtr.Zero,r.X-(staged?Far:0),r.Y,r.Width,r.Height,SWP_NOACTIVATE|0x0004);
#else
            w.Show();
            SetWindowPos(new WindowInteropHelper(w).Handle,new IntPtr(-1),r.X,r.Y,r.Width,r.Height,SWP_NOACTIVATE);
#endif
        }
#if !QA
        Front();TakeEsc();
        OpenFeed();
#else
        if(staged)OpenFeed();
#endif
        UpdateBreak();
    }
    // Windows does not let a program take the keyboard from the one the user is typing in, so a break that was opened by the
    // timer has no focus. While it is open, Esc is a hot key and works wherever the keyboard is. It belongs to a hidden window,
    // because a hot key without a window is lost while a MessageBox of this program is open.
    [DllImport("user32.dll")]static extern bool RegisterHotKey(IntPtr hwnd,int id,uint modifiers,uint key);
    [DllImport("user32.dll")]static extern bool UnregisterHotKey(IntPtr hwnd,int id);
    // An Esc typed for the program below at the moment the break appears still goes there and does not end the break.
    async void TakeEsc(){await Task.Delay(600);if(breaking)EscKey(true);}
    HwndSource esc;
    void EscKey(bool on){
        if(!on){if(esc!=null)UnregisterHotKey(esc.Handle,1);return;}
        if(esc==null){
            esc=new HwndSource(0,0,0,0,0,"Vstan",new IntPtr(-3));
            esc.AddHook((IntPtr h,int m,IntPtr w,IntPtr l,ref bool done)=>{
                if(m==0x312){done=true;esc.Dispatcher.BeginInvoke(new Action(()=>EndBreak(false)));}
                return IntPtr.Zero;
            });
        }
        RegisterHotKey(esc.Handle,1,0x4000,0x1B);
    }
    void Front(){
        if(!breaking||walls.Count==0)return;
        var first=walls.Find(p=>p.Win.ShowInTaskbar)??walls[0];first.Win.Activate();
    }
    async void RetryCamera(){
        if(!breaking || sensor!=null || quitting || !flow.Camera)return;
        cameraError="";flow.Proof.Gap(Tr("Connecting to the camera…"));lastCapture=lastSeen=Now;
        deserted=false;KeepScreen(true);
        CameraRun thisCamera=null;
        thisCamera=new CameraRun(false,(body,bmp)=>{
            if(!breaking || sensor!=thisCamera || !flow.Camera)return;
            var t=Now;lastCapture=t;
            if(body.Upper)lastSeen=t;
            flow.Observe(t,state.Profile,body);
            Follow();
        },msg=>{ if(sensor==thisCamera) BreakError(msg);});
        sensor=thisCamera;UpdateBreak();
        try{await thisCamera.Start(state.Profile.DeviceId);}
        catch(Exception e){if(breaking && sensor==thisCamera)BreakError(Tr("Check the camera shutter and the camera access in Windows. Code {0}",e.HResult.ToString("X8")));}
    }
    void BreakError(string msg){
        if(!breaking)return;
        cameraError=msg;brokenAt=Now;KeepScreen(false);      // the clock stands still, Windows may sleep as usual
        flow.Proof?.Gap(Tr("Camera is off"));
        StopCamera();
        UpdateBreak();
    }
    void StopCamera(){var old=sensor;sensor=null;if(old!=null)_=old.Close();}
    // Turns the camera on and off together with the current exercise.
    void Follow(){
        if(!breaking)return;
        if(flow.Finished){EndBreak(true);return;}
        if(flow.Timer && sensor!=null)StopCamera();
        if(flow.Timer)cameraError="";
        if(flow.Camera && sensor==null && cameraError.Length==0){
#if !QA
            lastCapture=lastSeen=Now;
            Say(Tr("Done. Get up slowly and come back to the camera, facing the screen."));
            RetryCamera();
            return;
#endif
        }
        UpdateBreak();
    }
    void BreakTick(double dt=0){
        if(!breaking)return;
        if(flow.Camera){
            flow.Proof.Watchdog(Now);
            if(cameraError.Length==0 && sensor!=null){
                if(Now-lastCapture>18) BreakError(Tr("No signal. Check the shutter and close other programs that use the camera."));
                else if(Now-lastSeen>75){BreakError(Tr("Nobody has been in the picture for a while. The remaining time is saved."));Leave();}
            }
            // An error nobody reacts to means the same.
            if(cameraError.Length>0 && !deserted && Now-brokenAt>150)Leave();
            if(flow.Confirmed || cameraError.Length>0){missing=-1;saidMissing=0;}
            else{
                if(missing<0)missing=Now;
                // One reminder for each loss. It helps when the person is not looking at the screen.
                double patience=flow.Proof.Seconds>0?7:13;
                if(saidMissing==0 && Now-missing>patience){saidMissing=Now;Say(flow.Proof.Seconds>0?Tr("I can’t see you. Stand facing the camera."):Tr("Stand so the camera can see your shoulders and hips."));}
            }
        }else{
            missing=-1;
            if(flow.Paused){
                if(pausedAt<0)pausedAt=Now;else if(!deserted && Now-pausedAt>150){KeepScreen(false);Leave();}
            }else if(pausedAt>=0){pausedAt=-1;if(deserted){deserted=false;KeepScreen(true);}}
            flow.Tick(dt);
            if(flow.Finished || flow.Camera){Follow();return;}
        }
        TendFeed();
        UpdateBreak();
    }
    void Leave()=>deserted=true;
    void Speak(){
        if(!flow.Active)return;
        if(flow.Index!=saidBlock || flow.Piece!=saidPiece){saidBlock=flow.Index;saidPiece=flow.Piece;saidLine=0;}
        var lines=flow.Step.Voice;
        // The greeting, the first command and the reminder follow each other, none of them is cut off.
        bool opening=flow.Index==0 && flow.In<14;
        if(opening && Talking)return;
        while(saidLine<lines.Count && flow.In>=lines[saidLine].At-.03){
            var line=lines[saidLine++];
            // After a long pause only the latest phrase is relevant.
            if(!opening && saidLine<lines.Count && flow.In>=lines[saidLine].At-.03)continue;
            Say(line.Text,line.Count);
            if(opening)return;
        }
    }
    void UpdateBreak(){
        if(!breaking)return;
        if(Trial && session.Blocks.Count>1 && flow.Camera){
            if(!flow.Confirmed && trialTracking){lastLost=flow.Now.Name;lostCount++;}
            trialTracking=flow.Confirmed;
        }
        bool moving=flow.Active && !(Trial && session.Blocks.Count==1);
        if(moving){Speak();if(!motionTimer.IsEnabled)motionTimer.Start();}
        else motionTimer.Stop();
        foreach(var p in walls)p.Panel.Update(flow,cameraError);
    }
    // Called once for every block that was completed or refused.
    void Finished(Block b){
        if(Trial)return;
        var t=state.More.Get(today);
        if(b.Skipped){if(!refused.Contains(b.Ex) && b.Ex.Id!="march")refused.Add(b.Ex);}
        else{
            t.Used[b.Ex.Id]=t.Times(b.Ex.Id)+1;
            if(!b.Camera)t.Timer+=b.Counted;
        }
        if(session.Kind!=Kind.Plan || b.Camera || !b.Ex.Timer)return;
        // The plan is recorded at once: an interruption later must not lead to a repeated set.
        string slot=Planner.SlotOf(b.Ex.Id);
        if(b.Skipped)t.Skipped.Add(slot);else t.Blocks.Add(slot);
        // A refused exercise leaves the circle incomplete. It is not offered again today and does not raise the load.
        if(day.Practice==0 && t.Skipped.Count==0 && t.Blocks.Count>0 && Planner.Remaining(state,today).Count==0){
            day.Practice++;day.Walked=true;
        }
        Save();
    }
    void SwapMove(){
        if(!breaking || Trial || session.Kind==Kind.Walk)return;
        var ex=flow.Now.Ex;
        // A skipped floor exercise is replaced by standing, so the break keeps its usual length.
        if(flow.Timer && session.Break && session.Blocks.Last().Camera){
            double rest=flow.Earned+flow.TimerSeconds+session.Blocks.Skip(flow.Index+1).Sum(b=>b.Counted),lack=state.BreakMinutes*60-rest;
            if(lack>1)session.Blocks.Last().Stages.Last().Seconds+=lack;
        }
        string things=flow.Now.Things,reason=flow.Now.Reason;bool asked=saidBlock==flow.Index && saidLine>1;
        flow.Swap();saidBlock=-1;
        Say(!flow.Camera?Tr("Skipping."):ex.Id=="march"?Tr("Okay. Shift your weight."):Tr("Okay. Just march."));
        if(flow.Camera && flow.Index<session.Blocks.Count){
            saidBlock=flow.Index;saidPiece=flow.Piece;saidLine=1;
            // The request for the mat and the chair stays on the screen, and is spoken if there was no time for it.
            if(things!=null){flow.Now.Remind(things,reason);if(asked)saidLine=2;}
        }
        Follow();
    }
    void PauseTimer(){
        if(!breaking || !flow.Timer)return;
        flow.Paused=!flow.Paused;Say(flow.Paused?Tr("Pause."):flow.Step.Title+".");UpdateBreak();
    }
    // The plan can wait for another break or be divided into short parts. The standing warm-up continues.
    void PostponePlan(bool parts){
        if(!breaking || session.Kind!=Kind.Plan || !flow.Camera || !session.Blocks.Skip(flow.Index).Any(b=>!b.Camera))return;
        var t=state.More.Get(today);
        if(parts){
            t.Parts=true;
            // Only the first of the remaining exercises stays in this break.
            var stay=session.Blocks.Skip(flow.Index).First(b=>!b.Camera);
            flow.Drop(b=>!b.Camera && b!=stay);
            if(flow.Now.Things!=null)Planner.Prepare(flow.Now,new[]{stay.Ex.Id});
            session.Part=true;session.Title=Tr("Part of the plan session");
            Say(Tr("Okay. One part now, the rest in other breaks."));
        }else{
            t.Later++;
            flow.Drop(b=>!b.Camera);
            // The rest of the break is filled with steps up to the usual length.
            double lack=state.BreakMinutes*60-session.Seconds;
            if(lack>1){
                int n=session.Blocks.Count;while(n-1>flow.Fixed && session.Blocks[n-1].Slow)n--;
                session.Blocks.Insert(n,Block.Standing(Library.Get("march"),lack));
            }
            flow.Join();
            foreach(var b in session.Blocks){b.Things=null;b.Stages[0].Tip=b.Slow?b.Stages[0].Tip:b.Ex.Tip;foreach(var s in b.Stages)s.Voice.RemoveAll(v=>v.At>1);}
            session.Kind=Kind.Light;session.Theme=Mark("Easy warm-up");session.Title=Tr(session.Theme);
            Say(t.Later>=Planner.MaxLater?Tr("Okay. I won’t suggest the session again today. Just a warm-up now."):Tr("Okay, the session is put off. Just a warm-up now."));
        }
        Save();UpdateBreak();
    }
    void EndBreak(bool success,bool sleep=false,bool pain=false){
        if(!breaking)return;
        bool completed=success && flow.Finished;
        motionTimer.Stop();
        breaking=false;tearing=true;
#if !QA
        EscKey(false);
#endif
        // The screens are free at once, even if the camera or the browser needs time to stop.
        foreach(var p in walls)p.Win?.Hide();
        StopCamera();CloseFeed();KeepScreen(false);
        foreach(var p in walls.ToArray()){p.Win?.Close();p.Release();}
        walls.Clear();tearing=false;cameraError="";
        var done=session;var run=flow;bool demo=Trial;bool motionCheck=demo && done.Blocks.Count>1;
        if(motionCheck){
            trialClean=completed && lostCount==0;
            trialResult=trialClean?Tr("All 25 seconds passed without a pause. Stand in the same place during a break."):
                lostCount>0?Tr("Pauses during the test: {0}. The last one was in “{1}”. Check that your shoulders and hips are visible, and face the camera.",lostCount,lastLost):
                Tr("The test was interrupted. You can repeat it whenever it suits you.");
        }
        if(!demo){
            var t=state.More.Get(today);
            if(pain)day.Stopped=true;
            if(done.Break){
                if(completed){day.Done++;t.Breaks++;t.Camera+=run.CameraSeconds;}
                else day.Skipped++;
                if(completed || run.Earned+run.TimerSeconds>=30)state.More.Remember(today,done,completed);
                work.Next();reminded=false;
            }else if(done.Kind==Kind.Walk && completed && done.Blocks[0].Done)day.Walked=true;
            Save();
        }
        session=null;flow=null;
        last=Now;
        if(quitting)return;
        if(!sleep)Say(completed?demo?Tr("Test passed."):done.Kind==Kind.Walk?Tr("Done. The walk is finished."):Noted(done)?Tr("Done. The exercises are recorded. You can get back to work."):done.Break?Tr("Done. The break is counted."):Tr("Done."):"");else Say("");
        if(win!=null && win.IsVisible){
            if(page==Page.Home || page==Page.Journal || page==Page.Moves || (page==Page.Camera && motionCheck))Render();
            if(demo)Notify(completed?motionCheck?Tr("Test passed: 25 seconds on your feet."):Tr("Standing position recognised. The timer was not reset."):Tr("The test was interrupted."));
        }
        if(!demo && !sleep)ShowAfter(done,run,completed,pain);
        Refresh();
    }
    // At least one exercise of the plan was really finished in this session.
    static bool Noted(Session s)=>s.Kind==Kind.Plan && s.Blocks.Any(b=>b.Done && !b.Skipped && b.Ex.Timer);
}
}
