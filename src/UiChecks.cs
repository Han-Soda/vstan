#if QA
using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Web.Script.Serialization;
using System.Runtime.InteropServices.WindowsRuntime;
using Windows.Graphics.Imaging;
using BitmapFrame=System.Windows.Media.Imaging.BitmapFrame;
using static Vstan.Lang;
using static Vstan.Ui;
namespace Vstan {
internal static partial class Check {
    public static string folder;
    static partial void Others(string[] args){
        if(args.Length==0){Console.WriteLine("Check.exe <folder> [film | smoke | doll [copy of VstanApp] | data <copy of VstanApp> | feed mock <clips> | feed tiktok | feed instagram]\nCheck.exe pose <pictures>\nSee README.md.");return;}
        string place=Path.GetFullPath(args[0]),what=args.Length>1?args[1]:"";
        var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
        Init();Feed.Mute=true;
        // The main set runs once for every language.
        foreach(var language in what==""?All.Select(l=>l.Key).ToArray():new[]{"en"}){
            folder=what==""?Path.Combine(place,language):place;Directory.CreateDirectory(folder);
            var shell=new Shell(new Vault(Path.Combine(folder,"state-"+DateTime.Now.Ticks)));shell.SetLanguage(language);
            if(what=="film")shell.FilmChecks();
            else if(what=="smoke")shell.Smoke();
            else if(what=="data")shell.DataCheck(args[2]);
            else if(what=="doll")shell.DollChecks(args.Length>2?args[2]:null);
            else if(what=="feed")shell.FeedChecks(args.Skip(2).ToArray());
            else if(what==""){Console.WriteLine("---- "+language);shell.Tests();}
            else throw new ArgumentException("Unknown mode "+what);
        }
        app.Shutdown();
    }
    public static void CheckIt(bool b,string msg){
        if(!b)throw new Exception("TEST FAILED: "+msg); Console.WriteLine("OK  "+msg);
    }
    public static byte[] Draw(FrameworkElement el,int width,int height){
        var size=new Size(width,height);
        el.Measure(size);el.Arrange(new Rect(size));el.UpdateLayout();
        var pic=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);
        pic.Render(el);
        var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(pic));
        using(var m=new MemoryStream()){enc.Save(m);return m.ToArray();}
    }
}
internal sealed partial class Shell {
    bool AllowSpeech=>false;
    bool staged;                           // real windows, but outside of the desktop
    double skew;                           // moves the clock of the application forward
    readonly List<string> said=new List<string>();
    static void Yes(bool b,string msg)=>Check.CheckIt(b,msg);
    void Snap(string name,int width=1150,int height=733,FrameworkElement target=null){
        if(target==null){Render();scroller.ScrollToTop();}
        File.WriteAllBytes(Path.Combine(Check.folder,name+".png"),Check.Draw(target??root,width,height));
        if(target==null)Console.WriteLine(name+" scroll="+scroller.ScrollableHeight+" width="+scroller.ViewportWidth);
    }
    static Body Fake(double sh,double hip,double width,double conf=.8,bool bent=false){
        var p=new float[51];
        void set(int i,double x,double y){p[i*3+1]=(float)x;p[i*3]=(float)y;p[i*3+2]=(float)conf;}
        set(5,.5-width*.5,sh);set(6,.5+width*.5,sh);
        set(11,.5-width*.34,hip);set(12,.5+width*.34,hip);
        set(13,.5-width*.3,bent?hip+.01:hip+.27);set(14,.5+width*.3,bent?hip+.01:hip+.27);
        return Body.Read(p,360,360);
    }
    static void Press(Button b)=>b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    // A break without real windows. The clock of the camera is driven by hand.
    OverlayPanel Open(Session s,bool video=false){
        SetupMotion();CloseAfter();said.Clear();refused.Clear();feedProblem="";deserted=false;pausedAt=-1;
        breaking=true;session=s;flow=new Flow(s){Closed=Finished};saidBlock=saidPiece=-1;saidLine=0;cameraError="";lostCount=0;trialTracking=false;missing=-1;
        walls.Clear();var w=new Wall{Main=true,Panel=new OverlayPanel(s,LiveDeck(),video)};walls.Add(w);UpdateBreak();fake=1000;return w.Panel;
    }
    double fake;
    void Stand(double seconds){
        double end=flow.Earned+seconds;int guard=0;
        while(breaking && flow!=null && flow.Camera && flow.Earned<end-.001 && guard++<20000){fake+=.2;flow.Confirm(fake,"");Follow();}
    }
    void Wait(double seconds){
        for(double t=0;t<seconds && breaking && flow!=null && flow.Timer;t+=.2)BreakTick(.2);
    }
    internal void Tests(){
        if(Code=="en"){CheckMotion();CheckBodies();CheckFlow();CheckPlanner();}
        CheckVoice();
        var cal=new Calibration{DeviceId="dummy",Label="Integrated Camera",Date="2026-12-20"};
        var sitting=Fake(.63,1.3,.44);var standing=Fake(.25,.68,.26);
        var sampler=new Sampler();bool ok=false;
        for(int i=0;i<16;i++)ok=sampler.Add(sitting,false,cal);
        Yes(ok && !cal.Valid(),"Sitting alone cannot enable timer");
        for(int i=0;i<20;i++)ok=sampler.Add(sitting,true,cal);
        Yes(!ok && !cal.Valid(),"Identical poses rejected");
        for(int i=0;i<16;i++)ok=sampler.Add(standing,true,cal);
        Yes(ok && cal.Valid(),"Two stable positions");
        Yes(cal.Classify(sitting)!="" && cal.Classify(standing)=="","Standing vs sitting");
        Yes(cal.Classify(Fake(.22,.6,.28,.05))!="" && cal.Classify(Fake(.23,.66,.23,.7,true))!="","Low confidence and bent knees rejected");
        Yes(cal.Classify(Fake(.16,1.1,.37))!="" && cal.Classify(Fake(.28,.65,.46))!="","Head only and moving closer rejected");
        var gate=new Proof(120);
        for(int i=0;i<2000;i++)gate.Observe(i*.2,cal.Classify(sitting));
        Yes(gate.Seconds==0 && !gate.Done,"Six minutes sitting gives zero seconds");
        for(int i=2000;i<2200;i++)gate.Observe(i*.2,cal.Classify(standing));
        var elapsed=gate.Seconds;
        gate.Watchdog(480);
        Yes(elapsed>37 && elapsed<41 && !gate.Verified,"No fresh frames pauses timer");
        gate.Observe(1500,"");gate.Observe(1500.2,"");gate.Observe(1501,"missing");
        Yes(gate.Seconds==elapsed,"Frame loss and long gaps never count");
        for(int i=0;i<600;i++)gate.Observe(1502+i*.2,"");
        Yes(gate.Done && gate.Seconds==120,"Real 120 s total required");
        var clock=new WorkClock(0,35);
        for(int i=0;i<2099;i++) clock.Tick(1,true);
        Yes(!clock.Tick(60,true)&&!clock.Tick(1,false)&&clock.Tick(1,true),"Work timer pauses on sleep and idle");
        Yes(Plan.Days.Length==12 && Plan.Days.Zip(Plan.Days.Skip(1),(a,b)=>b-a).Min()==2,"Rest between all sessions");

        Snap("01_home");Go(Page.Camera);Snap("02_camera");
        setup=new Calib{Mode=Phase.Preview};Snap("03_preview");
        setup=new Calib{Mode=Phase.Ready,C=cal};Snap("04_calibrated");
        setup=null;state.Profile=cal;state.Enabled=true;work.Time=396;
        state.Start=Store.Key(today.AddDays(-11));selected=index;day.Done=3;day.Skipped=1;day.Walked=true;day.Read=true;
        Yes(state.Load(today)==-1,"Check-in before exercise");
        Go(Page.Moves);Snap("05_moves_no_log");
        day.Level=2;day.Morning=1;day.Walk=25;day.Seat=40;day.Note="Test entry";
        for(int i=1;i<=7;i++){var d=state.Get(today.AddDays(-i));d.Level=2+i%3;d.Morning=1;if(i==2||i==5)d.Practice=1;}
        state.Get(today.AddDays(-3)).Level=3;
        var tally=state.More.Get(today);tally.Camera=360;tally.Timer=0;tally.Breaks=3;
        Go(Page.Home);Snap("06_home_on");Go(Page.Calendar);Snap("07_calendar");Go(Page.Journal);Snap("08_journal");
        Go(Page.Options);Snap("09_options");Go(Page.Guide);Snap("10_help");OpenTopic(TopicDesk);Snap("11_desk");OpenTopic(TopicWalk);Snap("11_walk");OpenTopic(TopicWorse);Snap("11_worse");
        OpenTopic(TopicCamera);Snap("12_camera_guide");OpenTopic(TopicSources);Snap("13_sources");
        foreach(int n in new[]{1,5,10,17,25,31}){selected=n;page=Page.Calendar;Snap("07_calendar_"+n);}
        Go(Page.Moves);Snap("14_moves");chosen="dog";Snap("15_moves_dog");chosen="bridge";Snap("16_moves_extra");
        // The card of any exercise fits the page on any day.
        foreach(int kind in new[]{0,1,2,3}){
            int feel=day.Morning;if(kind==1)day.Morning=-1;if(kind==2)day.Morning=2;if(kind==3)state.More.Get(today).Blocks.Add("dog");
            foreach(var e in Library.All){
                chosen=e.Id;Render();Check.Draw(root,1150,733);
                if(scroller.ScrollableHeight>0)throw new Exception($"The page of exercises does not fit: {e.Id}, day {kind}, {scroller.ScrollableHeight:F0}");
            }
            day.Morning=feel;state.More.Get(today).Blocks.Clear();
        }
        chosen="march";Yes(true,"Every exercise fits its page");
        Go(Page.Video);Snap("17_video_off");state.More.Feed="tiktok";Snap("18_video_tiktok");state.More.Feed="instagram";state.More.FeedIn.Add("instagram");Snap("19_video_instagram");
        state.More.FeedIn.Clear();state.More.Feed="off";

        CheckSessions();CheckSamples();CheckAfter();CheckData();
        Yes(!Directory.EnumerateFiles(vault.Root,"*",SearchOption.AllDirectories).Any(f=>f.EndsWith(".jpg")||f.EndsWith(".png")),"No media in state directory");
        foreach(var m in Missing)Console.WriteLine("  ! no translation: "+m);
        Yes(Missing.Count==0,"Every text that was shown is translated");
        Console.WriteLine("ALL OK");
    }
    void CheckSessions(){
        // An ordinary break from the first second to the record in the diary.
        int done=day.Done,skip=day.Skipped;double camera=state.More.Get(today).Camera;
        var s=Planner.Warmup(state,today,new Random(5),today.AddHours(11));var p=Open(s);
        Snap("20_break_start",1280,720,p.View);
        Yes(p.Head.Text==Tr("Time to stand up") && said.Count==0 && !motionTimer.IsEnabled,"The break waits for a standing person");
        Stand(3);Yes(p.Head.Text==s.Blocks[0].Name && said.Count==1 && motionTimer.IsEnabled,"The first movement starts with one phrase");
        for(int i=1;i<s.Blocks.Count;i++){
            while(breaking && flow.Index<i)Stand(1);
            Stand(1);if(p.Head.Text!=flow.Step.Title || said.Last()!=flow.Step.Voice[0].Text)throw new Exception("Movement "+i+" is not announced");
            if(i<4)Snap("21_move_"+i,1280,720,p.View);
        }
        flow.Proof.Gap(Tr("Come back into the picture, facing the camera"));UpdateBreak();double kept=flow.Earned;
        Yes(!motionTimer.IsEnabled && p.Head.Text==Tr("Stand up to continue") && flow.Earned==kept,"A pause keeps the movement and the seconds");
        Snap("22_pause",1280,720,p.View);
        BreakError(Tr("No signal. Check the shutter and close other programs that use the camera."));Snap("23_error",1280,720,p.View);
        Yes(p.Retry.Visibility==Visibility.Visible && breaking,"A camera error does not close the break");cameraError="";
        Stand(200);
        Yes(!breaking && day.Done==done+1 && day.Skipped==skip && work.Time==0 && Math.Abs(state.More.Get(today).Camera-camera-120)<.01,"A finished break is recorded once");
        Yes(state.More.History.Last().Ids==s.Ids && state.More.History.Last().Done,"The sequence is remembered");

        // With the video column: the same content in the other layout.
        s=Planner.Warmup(state,today,new Random(12),today.AddHours(12));p=Open(s,true);Stand(30);Snap("24_tall",1260,1024,p.View);
        work.Time=77;Press(p.Quit);Yes(!breaking && day.Skipped==skip+1 && work.Time==0,"Emergency exit gives no credit");

        // The complete circle of the plan.
        day.Practice=0;day.Stopped=false;state.More.Get(today).Blocks.Clear();
        Yes(Planner.Ready(state,today),"A training day");
        double timed=state.More.Get(today).Timer;done=day.Done;
        s=Planner.Circle(state,today,new Random(2));p=Open(s);Stand(4);Snap("30_plan_warmup",1280,720,p.View);
        Yes(p.Later.Visibility==Visibility.Visible,"The plan can be postponed from the screen");
        Stand(118);Yes(flow.Timer && sensor==null && p.Signal.Text!=Tr("In the picture  ·  processed on this PC"),"The camera is off for the floor");
        Snap("31_plan_prepare",1280,720,p.View);
        Wait(25);Snap("32_plan_dog",1280,720,p.View);Wait(1.6);Yes(said.Contains(Tr("Reach.")) && said.Contains(Tr("four")) && said.Contains(Tr("one")),"The voice counts the hold");
        Press(p.Pause);double at=flow.In;Wait(3);Yes(flow.Paused && flow.In==at,"Pause on the floor");Press(p.Pause);
        while(breaking && flow.Now.Ex.Id=="dog")Wait(1);
        Yes(state.More.Get(today).Blocks.SequenceEqual(new[]{"dog"}) && day.Practice==0,"The first part is recorded at once");
        Wait(37);Snap("33_plan_side",1280,720,p.View);
        while(breaking && flow.Now.Ex.Id=="side")Wait(1);
        Wait(37);Snap("34_plan_seat",1280,720,p.View);
        while(breaking && flow.Timer)Wait(1);
        Yes(breaking && flow.Camera && day.Practice==1 && p.Head.Text==Tr("Stand up to continue"),"The circle is recorded, the camera is needed for the last steps");
        Snap("35_plan_return",1280,720,p.View);
        Stand(30);var t=state.More.Get(today);
        Yes(!breaking && day.Practice==1 && day.Done==done+1 && Math.Abs(t.Timer-timed-s.TimerSeconds)<.5 && !Planner.Permitted(state,today),"The daily norm is done exactly once");
        for(int i=0;i<20;i++)if(Planner.Next(state,today,new Random(i)).Kind==Kind.Plan)throw new Exception("A second circle");
        Yes(true,"No second circle on the same day");

        // Interrupted after the first exercise: the rest comes later, nothing is repeated.
        day.Practice=0;t.Blocks.Clear();t.Skipped.Clear();skip=day.Skipped;
        s=Planner.Circle(state,today,new Random(2));Open(s);Stand(121);while(breaking && flow.Now.Ex.Id=="dog")Wait(1);
        Suspend(true);Suspend(false);
        Yes(!breaking && day.Skipped==skip+1 && t.Blocks.Count==1 && day.Practice==0,"Locking Windows keeps the finished part");
        state.More.History.Add(new Past{Kind="Light",Title="x",Ids="march"});
        var rest=Planner.Next(state,today,new Random(1));Yes(rest.Part && rest.Blocks.Count(b=>!b.Camera)==1 && rest.Blocks.First(b=>!b.Camera).Ex.Id=="side","Only the missing part is offered");

        // Refused exercises are not a finished circle and do not raise the load.
        t.Blocks.Clear();t.Skipped.Clear();day.Practice=0;p=Open(Planner.Circle(state,today,new Random(2)));Stand(121);
        while(breaking && flow.Now.Ex.Id=="dog")Wait(1);
        Press(p.Swap);Press(p.Swap);Stand(30);
        Yes(!breaking && day.Practice==0 && t.Blocks.SequenceEqual(new[]{"dog"}) && t.Skipped.Count==2 && !Planner.Permitted(state,today),"Two refused exercises leave the circle incomplete, but it is not offered again");
        t.Blocks.Clear();t.Skipped.Clear();p=Open(Planner.Circle(state,today,new Random(2)));var all=session;Stand(121);Press(p.Swap);Press(p.Swap);Press(p.Swap);Stand(30);
        Yes(!breaking && !Noted(all) && t.Blocks.Count==0,"Nothing is announced as recorded when every exercise was refused");
        t.Skipped.Clear();done=day.Done;
        // Divided at any moment and at any load, the floor exercise always follows the confirmed warm-up.
        foreach(int bad in new[]{0,1})foreach(double when in new[]{0.0,20,55,100}){
            var y=state.Get(today.AddDays(-1));int m=y.Morning;if(bad==1)y.Morning=2;t.Parts=false;
            p=Open(Planner.Circle(state,today,new Random(2)));if(when>0)Stand(when);Press(p.Parts);
            var order=session.Blocks;int floorAt=order.FindIndex(b=>!b.Camera);
            if(order.Count(b=>!b.Camera)!=1 || floorAt!=order.Count-2 || flow.S.Blocks.Take(floorAt).Sum(b=>b.Seconds)!=120)throw new Exception($"Wrong order of parts at {when} s");
            Stand(120);if(!flow.Timer || flow.CameraSeconds<119.9)throw new Exception("The floor starts too early");
            EndBreak(false);y.Morning=m;
        }
        t.Parts=false;Yes(true,"Parts of the plan never get into the confirmed warm-up");
        p=Open(Planner.Circle(state,today,new Random(2)));Stand(2);string chair=Tr("a sturdy chair without wheels"),mat=Tr("a mat");bool both=p.Desc.Text.EndsWith(Tr("Set out {0}.",Tr("a mat and a sturdy chair without wheels")));Press(p.Parts);Stand(4);
        Yes(both && p.Desc.Text.EndsWith(Tr("Set out {0}.",mat)) && said.Contains(Tr("While you march, set out {0}.",mat)) && !said.Any(v=>v.Contains(chair)),"A divided plan asks only for the things of its own part");
        EndBreak(false);t.Parts=false;
        p=Open(Planner.Circle(state,today,new Random(2)));Stand(6);Press(p.Swap);Stand(1);Press(p.Parts);
        Yes(flow.Index==1 && p.Desc.Text==Tr("Gently shift your weight.")+" "+Tr("Set out {0}.",mat),"The same after the first movement was replaced");EndBreak(false);t.Parts=false;
        CheckOpening();
        foreach(bool part in new[]{true,false})foreach(int minutes in new[]{2,3}){
            state.BreakMinutes=minutes;p=Open(Planner.Circle(state,today,new Random(2),part));Stand(10);int once=day.Done;Press(p.Later);
            if(session.HasTimer || session.Seconds<minutes*60-.01)throw new Exception("Short break after a postponed plan "+session.Seconds);
            double all2=session.Seconds;Stand(400);if(breaking || day.Done!=once+1)throw new Exception("Postponed break does not end "+all2);t.Later=0;
        }
        state.BreakMinutes=2;Yes(true,"A postponed plan leaves a break of the usual length");
        foreach(bool cat in new[]{true,false}){
            var short1=cat?null:Planner.Circle(state,today,new Random(2),true);
            for(int i=0;cat && i<400 && short1==null;i++){var w=Planner.Warmup(Healthy(12,today),today,new Random(i),today);if(w.HasTimer)short1=w;}
            double before=t.Camera;int once=day.Done;p=Open(short1);while(breaking && !flow.Timer)Stand(1);Press(p.Swap);Stand(300);
            if(breaking || day.Done!=once+1 || t.Camera-before<119.9)throw new Exception("A skipped floor exercise shortens the break: "+(t.Camera-before));
            t.Skipped.Clear();t.Blocks.Clear();
        }
        Yes(true,"A skipped floor exercise is replaced by standing");

        // Pain, replacement and postponement.
        t.Blocks.Clear();p=Open(Planner.Circle(state,today,new Random(2)));Stand(20);Press(p.Parts);
        Yes(session.Part && session.Blocks.Count(b=>!b.Camera)==1 && t.Parts,"The plan is divided from the screen");
        Snap("36_plan_part",1280,720,p.View);EndBreak(false);t.Parts=false;
        p=Open(Planner.Circle(state,today,new Random(2)));Stand(20);Press(p.Later);
        Yes(session.Kind==Kind.Light && !session.HasTimer && t.Later==1,"The plan is moved to another break");Stand(200);Yes(!breaking,"and the warm-up is finished");
        s=new Session{Title="Steadiness"};s.Blocks.Add(Block.Standing(Library.Get("march"),20));s.Blocks.Add(Block.Standing(Library.Get("balance"),30));s.Blocks.Add(Block.Calm(20));
        p=Open(s);Stand(24);Press(p.Swap);Yes(flow.Now.Ex.Id=="march" && refused.Single().Id=="balance" && breaking,"An unpleasant movement is replaced by steps");
        Stand(3);Press(p.Pain);Yes(!breaking && day.Stopped && Planner.ToneOf(state,today)==Tone.Gentle && !Planner.Permitted(state,today),"Pain makes the rest of the day gentle");
        Go(Page.Home);Snap("37_home_gentle");day.Stopped=false;t.Later=0;

        // Camera checks do not touch the statistics.
        work.Time=178.75;done=day.Done;skip=day.Skipped;camera=t.Camera;int past=state.More.History.Count;
        p=Open(Planner.Trial(false));Stand(2);Snap("38_test_pose",1280,720,p.View);Stand(5);
        Yes(!breaking && work.Time==178.75 && day.Done==done && day.Skipped==skip,"5 s camera check cannot change work history");
        p=Open(Planner.Trial(true));Stand(8);Snap("39_test_moves",1280,720,p.View);Stand(30);
        Yes(!breaking && trialClean && trialResult==Tr("All 25 seconds passed without a pause. Stand in the same place during a break.") && t.Camera==camera && state.More.History.Count==past,"25 s motion check");
        foreach(bool wide in new[]{false,true}){
            p=Open(Planner.Trial(wide));string first=p.NextLabel.Text+" "+p.Next.Text;Stand(wide?22:2);flow.Proof.Gap(Tr("Come back into the picture, facing the camera"));UpdateBreak();
            string after1=Tr("After the test"),none=Tr("No entry in the diary");if((first==after1+" "+none)==wide || p.NextLabel.Text!=after1 || p.Next.Text!=none)throw new Exception("Labels of the camera test: "+first+" / "+p.NextLabel.Text+" "+p.Next.Text);
            EndBreak(false);
        }
        trialClean=true;trialResult=Tr("All 25 seconds passed without a pause. Stand in the same place during a break.");
        Go(Page.Camera);Snap("40_camera_report");
        p=Open(Planner.Trial(true));Stand(7);flow.Proof.Gap(Tr("Come back into the picture, facing the camera"));UpdateBreak();UpdateBreak();Press(p.Quit);
        Yes(!trialClean && lostCount==1 && trialResult.Contains(Library.Get("reach").Name),"Lost position is reported once");
        done=day.Done;day.Walked=false;p=Open(Planner.Walking());Wait(10);
        Yes(p.Swap.Visibility==Visibility.Collapsed,"A walk cannot be skipped to the end");Press(p.Quit);Yes(!day.Walked,"An interrupted walk is not recorded");
        Open(Planner.Walking());while(breaking)Wait(5);
        Yes(day.Walked && day.Done==done,"A timed walk is not a confirmed break");
        CheckAbsence();
    }
    // The greeting, the first command and the reminder with real lengths of the phrases, whenever the person gets up.
    void CheckOpening(){
        if(Length("Check.")<=0)return;
        slowVoice=true;int runs=0;string seat=Tr("a sturdy chair without wheels"),things=Tr("a mat and a sturdy chair without wheels");var t=state.More.Get(today);
        foreach(double up in new[]{.2,1,2,3,4,5,6,7,9,12})foreach(int kind in new[]{0,1,2}){
            var s=kind==0?Planner.Circle(state,today,new Random(2)):kind==1?Planner.Circle(state,today,new Random(2),true):null;
            for(int i=0;s==null;i++){var w=Planner.Warmup(Healthy(12,today),today,new Random(i),today);if(w.HasTimer)s=w;}
            Open(s);cut.Clear();talkEnd=0;Say(s.Intro+" "+Tr("Take a step back, as in the setup."));skew+=up;
            for(double q=0;q<17;q+=.2){skew+=.2;fake+=.2;flow.Confirm(fake,"");UpdateBreak();}
            string first=s.Blocks[0].Stages[0].Voice[0].Text,note=s.Blocks[0].Stages[0].Voice[1].Text;
            if(cut.Count>0 || !said.Contains(first) || said.IndexOf(note)<said.IndexOf(first))throw new Exception($"The opening is cut off when the person gets up after {up} s: {string.Join("; ",cut)} | {string.Join(" / ",said)}");
            runs++;EndBreak(false);
        }
        Yes(true,"The greeting, the first command and the reminder are heard completely: "+runs+" cases");
        // The request for the things moves to the movement that replaces the first one.
        foreach(double when in new[]{1.0,4,9}){
            var s=Planner.Circle(state,today,new Random(2));var p=Open(s);cut.Clear();heard.Clear();talkEnd=0;
            void walk(double sec){for(double q=0;q<sec;q+=.2){skew+=.2;fake+=.2;flow.Confirm(fake,"");UpdateBreak();}}
            walk(when);bool before=heard.Any(h=>h.Contains(seat));SwapMove();walk(12);
            if(!p.Desc.Text.Contains(things) || heard.Count(h=>h.Contains(seat))!=1)throw new Exception($"The request is lost after a replacement at {when} s, spoken before {before}: {string.Join(" / ",heard)}");
            EndBreak(false);
        }
        Yes(true,"A replaced first movement still asks for the mat and the chair");
        // The floor part with real lengths of the phrases. The voice reports silence after a phrase as speech.
        int holds=0;
        foreach(var id in new[]{"dog","side","curl"}){
            var s=new Session{Title="Voice"};s.Blocks.Add(Block.Calm(10));s.Blocks.Add(Doses.Make(id,2));s.Blocks.Add(Block.Calm(20));
            Open(s);cut.Clear();heard.Clear();talkEnd=0;while(flow.Camera){skew+=.2;Stand(.2);}
            foreach(var stage in s.Blocks[1].Stages.ToArray()){
                int from=heard.Count;while(breaking && flow.Timer && flow.Step==stage){skew+=.1;BreakTick(.1);}
                if(!stage.Voice.Any(v=>v.Count))continue;
                holds++;var numbers=heard.Skip(from).Where(h=>stage.Voice.Any(v=>v.Count&&v.Text==h));
                if(!numbers.SequenceEqual(stage.Voice.Where(v=>v.Count).Select(v=>v.Text)))throw new Exception($"{id}: the count is not complete: {string.Join(" ",heard.Skip(from))}");
            }
            if(cut.Count>0)throw new Exception(id+" cuts: "+string.Join("; ",cut));
            EndBreak(false);
        }
        Yes(holds>=12,"Every number of the count is spoken: "+holds+" holds");
        // Without a camera the timer starts at once, but the greeting still goes first.
        var profile=state.Profile;state.Profile=null;heard.Clear();cut.Clear();talkEnd=0;
        StartSession(Planner.Circle(state,today,new Random(2)));for(double q=0;q<16;q+=.2){skew+=.2;BreakTick(.2);}
        Yes(cut.Count==0 && heard.Count==3 && heard[0]==Tr("Time to stand up. Plan session today.") && heard[1]==Library.Get("march").Cue && heard[2].Contains(things),"Without a camera nothing is lost at the start: "+string.Join(" / ",heard));
        EndBreak(false);state.Profile=profile;
        slowVoice=false;talkEnd=0;skew=0;last=Now;t.Blocks.Clear();t.Skipped.Clear();
    }
    // The clock of the application is moved instead of waiting.
    void CheckAbsence(){
        var s=Planner.Warmup(state,today,new Random(5),today);Open(s);sensor=new CameraRun(false,(a,b)=>{},m=>{});
        feed=new Feed(vault.Root,"tiktok",50);lastCapture=lastSeen=Now;absent=-1;deserted=false;
        BreakTick(.15);Yes(breaking && !feed.Waiting,"The video starts together with the break");
        skew+=30;lastCapture=Now;BreakTick(.15);skew+=30;lastCapture=Now;BreakTick(.15);Yes(feed.Waiting,"The video waits when nobody comes");
        skew+=30;lastCapture=Now;BreakTick(.15);BreakTick(.15);
        Yes(breaking && deserted && sensor==null && feed.Waiting && cameraError==Tr("Nobody has been in the picture for a while. The remaining time is saved."),"Later the camera is off, the video still waits and the screen may sleep");
        walls[0].Win=new Window();var asked=feed;feed.Changed=()=>FeedChanged(walls[0],asked);feed.Pretend(FeedState.Opening);skew+=40;BreakTick(.15);
        Yes(breaking && feed==null && feedProblem.Length>0,"A feed that never starts does not break the warm-up: "+feedProblem);
        var shown=walls[0].Panel;fake=1000;cameraError="";Stand(5);bool told=shown.Foot.Text.Contains(feedProblem);Stand(20);
        Yes(told && shown.Foot.Text==Tr("Easier: {0}",flow.Now.Ex.Easier),"The reason is shown for a moment, then the easier variant returns");
        EndBreak(false);feedProblem="";
        Open(Planner.Walking());feed=new Feed(vault.Root,"tiktok",50);BreakTick(.1);PauseTimer();BreakTick(.1);bool early=feed.Waiting;
        skew+=160;BreakTick(.1);bool long1=feed.Waiting&&deserted;PauseTimer();BreakTick(.1);
        Yes(!early && long1 && !feed.Waiting && !deserted && breaking,"A long pause on the floor stops the video, continuing brings it back");
        EndBreak(false);
        bool closed1=false;signIn=new Window();signIn.Closed+=(a,b)=>{closed1=true;signIn=null;};signInLeft=-1;
        AwaitSignIn();skew+=100;AwaitSignIn();bool waits=!closed1;skew+=25;AwaitSignIn();
        Yes(waits && closed1 && signIn==null,"The break waits two minutes for a sign-in that was left for another window");
        skew=0;last=Now;
    }
    void CheckSamples(){
        int done=day.Done;double before=work.Time;
        var v=sample=new Wall{Main=true};var s=Planner.Circle(state,today,new Random(1)).WithoutCamera();sampleFlow=new Flow(s);
        v.Panel=new OverlayPanel(s,SampleDeck(),false);JumpSample(0);Snap("41_example",1152,702,v.Panel.View);
        for(int i=0;i<s.Blocks.Count;i++){
            Press(v.Panel.Jumps[i]);
            if(v.Panel.Head.Text!=s.Blocks[i].Stages[0].Title || !motionTimer.IsEnabled || sensor!=null || breaking)throw new Exception("Bad example "+i);
        }
        Press(v.Panel.Pause);Yes(sampleFlow.Paused && !motionTimer.IsEnabled,"Example navigation and pause");
        Press(v.Panel.Quit);Yes(sample==null && sensor==null && work.Time==before && day.Done==done,"Example closes without camera or statistics");
        // Every movement in the panel, to look at the text and the figure together.
        foreach(var e in Library.All){
            var one=new Session{Title="Preview"};one.Blocks.Add(e.Timer?Doses.Make(e.Id,2):Block.Standing(e,e.Seconds));one.Blocks.Add(Block.Calm(20));
            var f=new Flow(one.WithoutCamera());var panel=new OverlayPanel(one,LiveDeck(),true);
            if(e.Timer){while(f.Step.Prepare)f.Tick(.2);for(int i=0;i<8;i++)f.Tick(.2);}else for(int i=0;i<(int)((e.Period*.45+.2)/.1);i++)f.Tick(.1);
            panel.Update(f,"");Snap("m_"+e.Id,1260,1024,panel.View);
        }
    }
    void CheckAfter(){
        var s=Planner.Warmup(state,today,new Random(5),today);var f=new Flow(s);double t=0;while(!f.Finished)f.Confirm(t+=.2,"");
        int m=day.Morning,l=day.Level;day.Morning=day.Level=-1;string got="";
        var view=AfterView(s,f,true,false,true,new List<Exercise>{Library.Get("balance")},"",(a,b)=>got=a);
        Snap("42_after_questions",430,470,Box(view,White,18,18));
        day.Morning=1;day.Level=2;day.Practice=0;state.More.Get(today).Blocks.Clear();Answered((a,b)=>got=a);Yes(got==Tr("Noted. The plan session will appear in one of the breaks."),"The short check-in opens the plan");
        day.Morning=2;Answered((a,b)=>got=a);Yes(got==Tr("Noted. Only gentle movements today."),"A bad morning is acknowledged");day.Morning=m;day.Level=l;
        Snap("43_after",430,150,Box(AfterView(s,f,true,false,false,new List<Exercise>(),"",(a,b)=>{}),White,18,18));
        Snap("44_after_pain",430,240,Box(AfterView(s,f,false,true,false,new List<Exercise>(),"",(a,b)=>{}),White,18,18));
    }
    static string Json(string file)=>Encoding.UTF8.GetString(ProtectedData.Unprotect(File.ReadAllBytes(file),null,DataProtectionScope.CurrentUser));
    static readonly string[] storeKeys={"Start","Days","Profile","WorkMinutes","BreakMinutes","Sound","Enabled","Elapsed","Latest"},
        dayKeys={"Done","Skipped","Practice","Level","Morning","Sharp","Read","Walked","Stopped","Desk","Other","Walk","Seat","Note"};
    void CheckData(){
        Save();
        var restored=vault.Read(today);
        Yes(restored.Ready() && restored.Get(today).Note==day.Note && restored.Enabled && restored.More.Get(today).Camera==state.More.Get(today).Camera,"DPAPI journal, state, calibration and break data persisted");

        var js=new JavaScriptSerializer();
        var saved=js.Deserialize<Dictionary<string,object>>(Json(Path.Combine(vault.Root,"state.dat")));
        var one=(Dictionary<string,object>)((Dictionary<string,object>)saved["Days"]).Values.First();
        Yes(saved.Keys.OrderBy(k=>k).SequenceEqual(storeKeys.OrderBy(k=>k)) && one.Keys.OrderBy(k=>k).SequenceEqual(dayKeys.OrderBy(k=>k)),"The format of state.dat has not changed");
        // The main file is replaced on its own. Nothing of the other one disappears.
        string dir=Path.Combine(Check.folder,"mixed-"+DateTime.Now.Ticks);var v=new Vault(dir);var a=v.Read(today);
        Yes(a.More.Language=="en","The first start is in English");
        a.More.Feed="tiktok";a.More.Off.Add("balance");a.More.Get(today).Timer=33;a.Get(today).Note="before";v.Save(a);
        var old=js.Deserialize<Dictionary<string,object>>(Json(Path.Combine(dir,"state.dat")));
        old["BreakMinutes"]=3;File.WriteAllBytes(Path.Combine(dir,"state.dat"),ProtectedData.Protect(Encoding.UTF8.GetBytes(js.Serialize(old)),null,DataProtectionScope.CurrentUser));
        var b=new Vault(dir).Read(today);
        Yes(b.BreakMinutes==3 && b.More.Feed=="tiktok" && b.More.Off.Contains("balance") && b.More.Get(today).Timer==33 && b.Get(today).Note=="before","The diary and the settings of the breaks are independent files");
        File.WriteAllText(Path.Combine(dir,"breaks.dat"),"damaged");File.Delete(Path.Combine(dir,"breaks.dat.bak"));
        var c=new Vault(dir);b=c.Read(today);Yes(b.Get(today).Note=="before" && b.More.Feed=="off" && c.Save(b),"Damaged break settings do not affect the diary");
    }
    // Reads a copy of real data and compares it before and after saving. Prints no personal values.
    internal void DataCheck(string dir){
        string file=Path.Combine(dir,"state.dat");var js=new JavaScriptSerializer();
        string before=Json(file);var v=new Vault(dir);var s=v.Read(DateTime.Today);
        Yes(v.Warning=="" && v.Save(s),"The copy is opened and saved");
        var a=js.Deserialize<Dictionary<string,object>>(before);var b=js.Deserialize<Dictionary<string,object>>(Json(file));
        foreach(var k in a.Keys)if(k!="Elapsed" && k!="Latest" && js.Serialize(a[k])!=js.Serialize(b[k]))throw new Exception("Changed: "+k);
        Yes(a.Keys.All(b.ContainsKey),"Every field is preserved, days in the diary: "+((Dictionary<string,object>)a["Days"]).Count+", camera "+(s.Ready()?"calibrated":"not calibrated"));
        for(int i=0;i<200;i++)Planner.Next(s,DateTime.Today,new Random(i));
        Yes(true,"Breaks are planned from the real diary");
    }
    [System.Runtime.InteropServices.DllImport("user32.dll")]static extern bool GetWindowRect(IntPtr h,out RECT r);
    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
    struct RECT { public int l,t,r,b; }
    internal void Smoke(){
        state.Profile=new Calibration{DeviceId="test-only",Label="test",StandY=.24,StandHip=.69,SitY=.72,StandWidth=.25,SitWidth=.5,Aspect=1.77};
        state.Enabled=true;
        Run(true);
        tray.Visible=false;
        var dispatcher=Application.Current.Dispatcher;
        Exception issue=null;
        dispatcher.BeginInvoke(new Action(async ()=>{
            try{
                Yes(!win.IsVisible && !breaking && setup==null && feed==null,"Tray start without camera, browser or foreground");
                var ids=await CameraInfo.List();
                Console.WriteLine("Camera names (enumeration only) "+string.Join(", ",ids.Select(z=>z.Name)));
                Go(Page.Camera);OpenSetup();
                for(int k=0;k<30 && setup.Mode==Phase.List;k++)await Task.Delay(100);
                Yes(setup.Runner==null && (setup.Mode==Phase.Pick || ids.Count==0),"Camera selection is opt-in");
                StopSetup();Go(Page.Home);
                var proc=Process.GetCurrentProcess();var cpu=proc.TotalProcessorTime;
                var st=Stopwatch.StartNew();
                await Task.Delay(6100);
                proc.Refresh();
                Console.WriteLine("Timer idle CPU "+(100*(proc.TotalProcessorTime-cpu).TotalMilliseconds/st.ElapsedMilliseconds/Environment.ProcessorCount).ToString("F3")+"% "+proc.WorkingSet64/1048576+" MiB private "+proc.PrivateMemorySize64/1048576+" MiB");
                Yes(sensor==null && setup==null && feed==null && !demoTimer.IsEnabled && !motionTimer.IsEnabled,"Timer does not open the camera or a browser");
                var probe=Path.Combine(Check.folder,"pose.jpg");
                if(File.Exists(probe))await Frames(probe);else Console.WriteLine("SKIP the path from a camera frame to the preview: put a photo of a standing person into "+probe);
                breaking=true;session=Planner.Warmup(state,today,new Random(3),DateTime.Now);flow=new Flow(session){Closed=Finished};lastCapture=lastSeen=Now;
                Reposition();
                var screens=System.Windows.Forms.Screen.AllScreens;
                Yes(screens.Length==walls.Count && walls.Count(w=>w.Main)==1,"Native window per display (hidden QA)");
                for(int i=0;i<screens.Length;i++){
                    var src=new System.Windows.Interop.WindowInteropHelper(walls[i].Win).Handle;
                    var rect=screens[i].Bounds;GetWindowRect(src,out var actual);
                    Yes(actual.l==rect.X && actual.t==rect.Y && actual.r==rect.Right && actual.b==rect.Bottom,$"Overlay bounds {rect}");
                }
                var panel=walls.Last();var evt=new KeyEventArgs(Keyboard.PrimaryDevice,System.Windows.Interop.HwndSource.FromHwnd(new System.Windows.Interop.WindowInteropHelper(panel.Win).Handle),0,Key.Escape){RoutedEvent=Keyboard.PreviewKeyDownEvent};
                panel.Win.RaiseEvent(evt);
                Yes(!breaking && walls.Count==0 && day.Done==0 && day.Skipped==1,"ESC closes every window without credit");
                Suspend(true);Yes(locked && !breaking,"Suspend"); Suspend(false);Yes(!locked,"Resume");
            }catch(Exception e){issue=e;}
            finally{Exit();}
        }));
        Application.Current.Run();
        if(issue!=null)throw issue;
        Console.WriteLine("Smoke OK");
    }
    async Task Frames(string probe){
        var source=BitmapFrame.Create(new Uri(probe));
        var bgra=new FormatConvertedBitmap(source,PixelFormats.Bgr32,null,0);
        int w=bgra.PixelWidth,h=bgra.PixelHeight;
        byte[] data=new byte[w*h*4];bgra.CopyPixels(data,w*4,0);
        using(var sample=new SoftwareBitmap(BitmapPixelFormat.Bgra8,w,h,BitmapAlphaMode.Ignore)){
            sample.CopyFromBuffer(data.AsBuffer());
            int pushed=0;string err=null;Body pose=null;BitmapSource preview=null;
            var testCam=new CameraRun(true,(p,b)=>{pushed++;pose=p;preview=b;},msg=>err=msg);
            await testCam.Simulate(sample);
            Yes(err==null && pushed==1 && pose!=null && pose.GoodStandingView && preview!=null && preview.IsFrozen,"WinRT color frame -> model -> UI preview");
            await testCam.Simulate(sample);
            Yes(pushed==1,"Duplicate frame rejected");
            Array.Clear(data,0,data.Length);sample.CopyFromBuffer(data.AsBuffer());
            await testCam.Simulate(sample);
            Yes(pushed==2 && !pose.Upper,"Blank lens cannot keep a previous result");
            await testCam.Close();
        }
    }
}
}
#endif
