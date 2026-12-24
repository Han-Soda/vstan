using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using static Vstan.Lang;
using static Vstan.Ui;
namespace Vstan {
internal sealed partial class Shell {
    enum Phase{List,Pick,Opening,Preview,Seat,Delay,Stand,Ready,Failed}
    sealed class Calib {
        internal Phase Mode;
        internal CameraRun Runner;
        internal Calibration C=new Calibration();
        internal Sampler Frames=new Sampler();
        internal List<CameraInfo> Choices;
        internal string LastHint="",Problem="";
        internal double Start,LastFrame,Delay;
    }
    Calib setup;
    Image selfie;
    Border phaseBar;
    TextBlock advice,phaseName;
    ComboBox devices;
    double setupStamp;
    async void OpenSetup(){
        if(setup!=null||breaking)return;
        var s=setup=new Calib{Mode=Phase.List,Start=Now,LastFrame=Now};
        Render();
        try {
            var list=await CameraInfo.List();
            if(s!=setup)return;
            if(list.Count==0){SetupFailure(s,Tr("Windows did not find a camera. Check the connection."));return;}
            s.Choices=list;s.Mode=Phase.Pick;Render();
        }catch {SetupFailure(s,Tr("Windows did not allow reading the list of cameras."));}
    }
    async void StartCameraSetup(){
        var s=setup;
        if(s==null || s.Mode!=Phase.Pick || !(devices.SelectedItem is CameraInfo info))return;
        s.C.DeviceId=info.Id;s.C.Label=info.Name;
        s.Mode=Phase.Opening;s.LastFrame=s.Start=Now;
        Render();
        try {
            s.Runner=new CameraRun(true,(p,b)=>SetupFrame(s,p,b),msg=>SetupFailure(s,msg));
            await s.Runner.Start(info.Id);
            if(s!=setup || s.Mode!=Phase.Opening)return;
            s.Mode=Phase.Preview; s.LastFrame=Now;Render();
        }catch (UnauthorizedAccessException){SetupFailure(s,Tr("Access to the camera is denied. Check the Windows privacy settings."));}
        catch(Exception e){ SetupFailure(s,Tr("The camera is not available. Close other programs that use it and try again. Code {0}",e.HResult.ToString("X8"))); }
    }
    void StopSetup(bool redraw=true){
        var s=setup;setup=null;
        if(s==null)return;
        if(selfie!=null)selfie.Source=null;
        if(s.Runner!=null)_=s.Runner.Close();
        s.Runner=null; Say("");last=Now;
        if(redraw && !quitting)Render();
    }
    void SetupFailure(Calib s,string problem){
        if(s!=setup || s.Mode==Phase.Failed || s.Mode==Phase.Ready)return;
        s.Problem=problem;s.Mode=Phase.Failed;
        if(s.Runner!=null)_=s.Runner.Close();s.Runner=null;
        if(selfie!=null)selfie.Source=null;
        Render();
    }
    void SetupFrame(Calib s,Body pose,BitmapSource snap){
        if(s!=setup || s.Mode==Phase.Failed || s.Mode==Phase.Ready)return;
        if(Now-s.LastFrame>.63)s.Frames.Clear();
        s.LastFrame=Now;
        if(selfie!=null)selfie.Source=snap;
        if(s.Mode==Phase.Preview){
            advice.Text=pose.Upper?Tr("I can see your shoulders. Sit as you do at work."):Tr("Sit facing the camera. Both shoulders have to be in the picture.");
        }
        if(s.Mode!=Phase.Seat && s.Mode!=Phase.Stand)return;
        bool standing=s.Mode==Phase.Stand;
        if(s.Frames.Add(pose,standing,s.C)){
            phaseBar.Width=260;
            if(!standing){
                s.Mode=Phase.Delay;s.Delay=Now+6;
                Say(Tr("Now stand up and take a step or two back. Show your shoulders and hips."));
            }else if(!s.C.Valid()){
                SetupFailure(s,Tr("The two positions are too similar. Your shoulders should be clearly higher when you stand. Change the camera angle and set up both positions again."));
            }else {
                s.C.Date=Store.Key(today);s.Mode=Phase.Ready;
                if(selfie!=null)selfie.Source=null;
                _=s.Runner.Close();s.Runner=null;
                Say(Tr("Done. You can sit down and turn on the timer."));Render();
            }
            return;
        }
        phaseBar.Width=260*s.Frames.Filled/16.0;
        advice.Text=s.Frames.Hint;
    }
    void SetupTick(){
        var s=setup; if(s==null)return;
        if(s.Mode==Phase.Failed || s.Mode==Phase.Pick || s.Mode==Phase.Ready){Refresh();return;}
        if(Now-s.Start>155){ SetupFailure(s,Tr("The setup took more than two minutes. The camera is off. Please try again."));return;}
        if(s.Mode==Phase.List || s.Mode==Phase.Opening){
            if(Now-s.Start>35)SetupFailure(s,Tr("Connecting is taking too long. Check the camera."));return;
        }
        if(Now-s.LastFrame>9){SetupFailure(s,Tr("No new frames. Check the shutter and close other programs that use the camera."));return;}
        if(s.Mode==Phase.Delay){
            phaseName.Text=Tr("Stand up  •  {0} s",Math.Max(0,Math.Ceiling(s.Delay-Now)).ToString("0"));
            advice.Text=Tr("Take a step or two back. Show both shoulders and your hips. Don’t change the camera angle.");
            if(Now>=s.Delay){s.Mode=Phase.Stand;s.Frames.Clear();phaseName.Text="2 / 2   "+Tr("Standing");phaseBar.Width=0;}
        }
        if(Now-setupStamp>1.3 && s.Mode==Phase.Stand){
            setupStamp=Now;
            if(Now-s.Delay>=6 && s.Frames.Filled==0 && s.Frames.Hint!=s.LastHint){
                s.LastHint=s.Frames.Hint;Say(s.LastHint);
            }
        }
        Refresh();
    }
    void Apply(){
        if(setup==null || setup.Mode!=Phase.Ready || !setup.C.Valid())return;
        state.Profile=setup.C;state.Enabled=true;work.Next();reminded=false;
        trialResult="";
        StopSetup(false);Save();Go(Page.Home);Notify(Tr("The camera is set up. The work countdown has started."));
    }
    FrameworkElement CameraPage(){
        var s=setup;
        var status=state.Ready()?Badge(Tr("Ready")):Badge(Tr("Not set up"),Cream,Orange);
        var guide=V(T(Tr("Where to sit and stand"),18,Ink,true),T(Tr("1. Put the laptop on a stable surface. Open the camera shutter. Sit as usual and show both shoulders."),14.3,Sub).Gap(t:12),
             T(Tr("2. At the signal, stand up and take a step or two back from the desk. Your shoulders and hips have to be visible together."),14.3,Sub).Gap(t:11),
             T(Tr("3. Stand still for a few seconds. Then save both positions."),14.3,Sub).Gap(t:11),
             L().Gap(t:15,b:12),T(Tr("If you move the laptop lid, the chair or the camera, set up both positions again. It works best when you are alone in the picture."),13.8,Sub));
        var note=Banner(Tr("Only on this computer"),Tr("Frames are not recorded. The microphone is not needed. Only the numbers that describe your position and the chosen device are saved."),Mint,Green);
        var right=V(Card(guide),note.Gap(t:12));
        if(s==null && state.Ready() && trialResult!="")
            right.Children.Insert(0,Banner(Tr("Last movement test"),trialResult,trialClean?Mint:Cream,trialClean?Green:Orange).Gap(b:12));
        StackPanel box;
        selfie=null;
        if(s==null){
            box=V(Between(T(Tr("Position check"),19,Ink,true),status),
                Box(Picture.Show(3,162),Paper,7,14).Gap(t:14,b:16),
                T(state.Ready()?Tr("Camera • {0}",state.Profile.Label):Tr("One-time setup needed"),17,Ink,true),
                T(state.Ready()?Tr("Set up on {0}. The movement test checks what is hardest for the camera: arms up, a raised knee and a step back. Neither test changes your statistics.",Date(state.Profile.Date)):
                Tr("Choose a camera first. It turns on only after you confirm. The setup takes about 20 seconds."),14.7,Sub).Gap(t:8,b:20),
                Act(state.Ready()?Tr("Set up again"):Tr("Choose a camera"),OpenSetup));
            if(state.Ready()){
                box.Children.Add(Quiet(Tr("Movement test  •  25 seconds"),()=>BeginBreak(true,true)).Gap(t:9));
                box.Children.Add(Quiet(Tr("Standing test  •  5 seconds"),()=>BeginBreak(true)).Gap(t:9));
                box.Children.Add(Act(Tr("Forget the calibration"),()=>{state.Profile=null;state.Enabled=false;work.Next();Save();Render();},Paper,Sub).Gap(t:9));
            }
        }else if(s.Mode==Phase.List || s.Mode==Phase.Opening){
            box=V(T(s.Mode==Phase.List?Tr("Looking for cameras…"):Tr("Connecting to the camera…"),19,Ink,true),
                T(Tr("If Windows asks for permission, allow access to the camera."),14.5,Sub).Gap(t:15,b:20),Quiet(Tr("Cancel"),()=>StopSetup()));
        }else if(s.Mode==Phase.Pick){
            devices=new ComboBox{ItemsSource=s.Choices,FontSize=15,Padding=new Thickness(10,9,10,9),
                  SelectedIndex=Math.Max(0,s.Choices.FindIndex(v=>v.Id==state.Profile?.DeviceId))};
            box=V(T(Tr("Choose a camera|heading"),20,Ink,true),devices.Gap(t:18,b:17),
                T(Tr("You will see a mirrored video here. It disappears as soon as the setup is finished. During normal use the camera turns on only for a break."),15,Sub),
                R(Act(Tr("Turn on the camera"),StartCameraSetup),Quiet(Tr("Cancel"),()=>StopSetup()).Gap(l:9)).Gap(t:21));
        }else if(s.Mode==Phase.Ready){
            box=V(Picture.Show(0,175),T(Tr("Both positions recognised"),22,Green,true),
              T(Tr("The camera is already off. Save the result, and your position will be checked in a break after every {0} minutes of work.",state.WorkMinutes),15,Sub).Gap(t:10,b:16),
              Act(Tr("Save and turn on the timer"),Apply),Quiet(Tr("Cancel the setup"),()=>StopSetup()).Gap(t:9));
        }else if(s.Mode==Phase.Failed){
            box=V(Banner(Tr("The setup has stopped"),s.Problem,Rose,Red),T(Tr("In Windows, open “Privacy & security” → “Camera” and allow access for desktop apps. This app does not change these permissions."),14,Sub).Gap(t:16,b:20),
                R(Act(Tr("Try again"),()=>{StopSetup(false);OpenSetup();}),Quiet(Tr("Cancel"),()=>StopSetup()).Gap(l:9)));
        }else{
            selfie=new Image{Height=254,Stretch=Stretch.Uniform,RenderTransformOrigin=new Point(.5,.5),RenderTransform=new ScaleTransform(-1,1)};
            phaseName=T("1 / 2   "+Tr("Sitting"),19,Ink,true);
            advice=T(Tr("Turn to face the camera."),15,Sub).H(58);
            phaseBar=Box(null,Lime,0,9).H(6).W(0).Align();
            var actions=R();
            if(s.Mode==Phase.Preview)actions.Children.Add(Act(Tr("Remember how I sit"),()=>{s.Mode=Phase.Seat;s.Frames.Clear();Render();}).Gap(r:9));
            actions.Children.Add(Quiet(Tr("Cancel")+" · Esc",()=>StopSetup()));
            box=V(Between(phaseName,Badge(Tr("Camera is on"),Rose,Red)),Box(selfie,Dark,6,13).Gap(t:12),
                 Box(phaseBar,Dark,0,9).W(260).H(6).Align().Gap(t:13),advice,actions.Gap(t:11));
        }
        return Split(Card(box,21).Top(),right,0,317,15);
    }
}
}

