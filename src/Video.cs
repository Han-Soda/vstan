using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Forms=System.Windows.Forms;
using static Vstan.Lang;
using static Vstan.Ui;
namespace Vstan {
internal sealed partial class Shell {
    Feed feed;                             // exists only during a break or an example
    Window signIn;
    string feedProblem="";
    double absent=-1;
    bool FeedWanted=>state.More.Feed!="off" && feedProblem.Length==0 && !Trial;

    async void OpenFeed(){
        var v=sample??walls.Find(w=>w.Main);
        if(v==null || v.Host==null || feed!=null)return;
        var place=v.Host;
        for(int i=0;i<60 && (place.Handle==IntPtr.Zero || place.W<40);i++)await Task.Delay(40);
        if(feed!=null || v.Host!=place || (v!=sample && !walls.Contains(v)))return;
        string service=state.More.Feed,mark=state.More.FeedMark;
        var f=feed=new Feed(vault.Root,service,state.More.FeedVolume){Fitted=state.More.FeedFit};
        f.Escape=()=>{if(sample!=null)DismissSample();else EndBreak(false);};
        f.Changed=()=>FeedChanged(v,f);
        await f.Open(place,Feed.Belongs(mark,service)&&mark.Length>0?mark:Feed.Home(service));
    }
    void FeedChanged(Wall v,Feed f){
        if(f!=feed)return;
        if(f.State==FeedState.Playing){
            v.Status.Visibility=Visibility.Collapsed;
            v.Service.Text=Feed.Label(state.More.Feed)+(f.Who=="guest"?"  ·  "+Tr("public feed"):"");
        }else if(f.State==FeedState.Failed){
            // The exercise takes the whole screen again and continues from the same second.
            feedProblem=f.Problem;CloseFeed();
            if(v==sample){v.Status.Text=feedProblem;return;}
            if(!breaking || !walls.Contains(v))return;
            Compose(v,session,false);v.Panel.Hint=feedProblem+" "+Tr("The warm-up goes on as usual.");UpdateBreak();
            // The keyboard may have been inside the page.
            if(v.Win.IsActive)v.Win.Focus();
        }
        RememberSign(f);
    }
    void RememberSign(Feed f){
        if(f.Who=="user" && !state.More.FeedIn.Contains(state.More.Feed))state.More.FeedIn.Add(state.More.Feed);
        if(f.Who=="guest")state.More.FeedIn.Remove(state.More.Feed);
    }
    void CloseFeed(bool restart=false){
        var f=feed;feed=null;absent=-1;
        if(f==null)return;
        if(!restart || f.Mark!="")state.More.FeedMark=f.Mark;
        if(f.Fitted!="")state.More.FeedFit=f.Fitted;
        RememberSign(f);f.Close();
    }
    void TendFeed(){
        if(feed==null)return;
        feed.Quiet(Talking);feed.Watch();
        // Watch may close a feed that never started.
        if(feed==null || !breaking)return;
        // Nobody in front of the camera: the video waits as well. Exercises on the floor are not watched.
        bool away=flow.Camera && !flow.Confirmed;
        if(!away)absent=-1;else if(absent<0)absent=Now;
        feed.Wait(deserted || state.More.FeedWaits && away && Now-absent>(flow.Earned+flow.TimerSeconds>0?8:25));
    }
    void SignIn(){
        if(Busy)return;
        string service=state.More.Feed;if(service=="off")return;
        string site=Feed.Label(service).Split(' ')[0];bool known=state.More.FeedIn.Contains(service);
        var status=T(Tr("Opening the page…"),15,Sub,true);
        var place=new FeedHost(0,true);signInLeft=-1;
        var popup=signIn=Host(Tr("Vstan")+"  •  "+(known?Tr("{0} account",site):Tr("Sign in to {0}|title",site)),Math.Min(SystemParameters.WorkArea.Width-40,1080),Math.Min(SystemParameters.WorkArea.Height-40,820));
        popup.Owner=win;popup.WindowStartupLocation=WindowStartupLocation.CenterOwner;popup.MinWidth=Math.Min(760,popup.Width);popup.MinHeight=Math.Min(520,popup.Height);
        var bar=Between(V(T(known?Tr("{0} account",site):Tr("Sign in to your {0} account",site),18,Ink,true),
            T(Tr("You enter the password on the {0} page. The app does not see it.",site)+" "+(service=="tiktok"?Tr("A QR code and your phone’s camera are the easiest way."):Tr("If signing in with Facebook does not work, use your username and password.")),13.8,Sub).Gap(t:3)),
            R(status,Act(Tr("Done"),()=>popup.Close()).Gap(l:16)),18).Gap(20,14,18,14);
        var layout=new DockPanel();DockPanel.SetDock(bar,Dock.Top);layout.Children.Add(bar);layout.Children.Add(place);popup.Content=layout;
        var f=new Feed(vault.Root,service,0,true);
        f.Changed=()=>{
            status.Text=f.State==FeedState.Failed?f.Problem:(f.Site==""?"":f.Site+"  ·  ")+(f.Who=="user"?Tr("Signed in"):f.Who=="guest"?Tr("Not signed in"):Tr("Opening the page…"));
            status.Foreground=B(f.Who=="user"?Green:Sub);
        };
        popup.ContentRendered+=async (s,e)=>{
            for(int i=0;i<60 && place.Handle==IntPtr.Zero;i++)await Task.Delay(40);
            if(signIn==popup)await f.Open(place,Feed.SignIn(service));
        };
        popup.PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Escape){e.Handled=true;popup.Close();}};
        popup.StateChanged+=(s,e)=>{if(popup.WindowState==WindowState.Minimized)popup.Close();};
        popup.Closing+=(s,e)=>{RememberSign(f);state.More.FeedMark="";f.Close();};
        popup.Closed+=(s,e)=>{signIn=null;place.Dispose();if(quitting)return;Save();if(win.IsVisible)Render();};
        popup.ShowDialog();
    }
    async void ForgetVideo(){
        if(Busy)return;
        if(MessageBox.Show(Tr("Delete the sign-ins and the history of the built-in browser? The videos on the sites and your accounts stay as they are, but you will have to sign in again."),Tr("Vstan"),MessageBoxButton.OKCancel,MessageBoxImage.Question)!=MessageBoxResult.OK)return;
        string dir=Path.Combine(vault.Root,"web","profile");bool gone=false;
        for(int i=0;i<6 && !gone;i++){
            try{if(Directory.Exists(dir))Directory.Delete(dir,true);gone=true;}catch{await Task.Delay(500);}
        }
        state.More.FeedIn.Clear();state.More.FeedMark="";Save();Render();
        Notify(gone?Tr("The sign-in data is deleted."):Tr("The browser is still closing. Try again in a minute."));
    }
    FrameworkElement VideoPage(){
        var m=state.More;bool on=m.Feed!="off";
        var kinds=R();
        foreach(var k in new[]{"tiktok","instagram","off"})kinds.Children.Add(Choice(Feed.Label(k),m.Feed==k,()=>{m.Feed=k;m.FeedMark="";Save();Render();}).Gap(r:8));
        var main=V(T(Tr("A feed during the break"),18,Ink,true),
            T(Tr("When a break starts, your feed opens next to the warm-up. The videos change by themselves. After the break the browser closes completely."),14.3,Sub).Gap(t:8,b:14),kinds);
        if(on){
            bool known=m.FeedIn.Contains(m.Feed);string site=Feed.Label(m.Feed).Split(' ')[0];
            main.Children.Add(L().Gap(t:18,b:15));
            main.Children.Add(Between(V(T(Tr("{0} account",site),16,Ink,true),T(known?Tr("Signed in. You see your own recommendations."):m.Feed=="tiktok"?Tr("TikTok does not show the feed without a sign-in. You need to sign in once."):Tr("Without a sign-in you get the public feed. Sign in to see your own recommendations."),13.8,Sub).Gap(t:4)),
                Badge(known?Tr("Signed in"):Tr("Sign-in needed"),known?Mint:Cream,known?Green:Orange)));
            main.Children.Add(R(Act(known?Tr("Open {0}",site):Tr("Sign in to {0}",site),SignIn),Quiet(Tr("Check the video"),()=>{feedProblem="";PreviewBreak(true);}).Gap(l:9)).Gap(t:13));
            main.Children.Add(T(Tr("Volume"),16,Ink,true).Gap(t:20,b:9));
            var loud=R();
            foreach(var p in new[]{(0,Tr("Mute|volume")),(25,Tr("Low")),(50,Tr("Medium")),(80,Tr("High"))})
                loud.Children.Add(Choice(p.Item2,m.FeedVolume==p.Item1,()=>{m.FeedVolume=p.Item1;Save();Render();}).Gap(r:7));
            main.Children.Add(loud);
            main.Children.Add(T(Tr("The video gets quieter while the voice speaks."),13.5,Sub).Gap(t:8,b:14));
            main.Children.Add(Flag(Tr("Pause it when I sit down or leave the picture"),m.FeedWaits,()=>{m.FeedWaits=!m.FeedWaits;Save();Render();}));
            var screens=Forms.Screen.AllScreens;
            if(screens.Length>1){
                main.Children.Add(T(Tr("Screen with the video"),16,Ink,true).Gap(t:19,b:9));
                var where=new WrapPanel().Gap(r:-5,b:-7);
                for(int i=0;i<screens.Length;i++){
                    var s=screens[i];bool chosen=m.FeedScreen==s.DeviceName||m.FeedScreen==""&&s.Primary||m.FeedScreen!=""&&s.Primary&&!screens.Any(q=>q.DeviceName==m.FeedScreen);
                    where.Children.Add(Choice((s.Primary?Tr("Main"):Tr("Screen {0}",i+1))+"  "+s.Bounds.Width+"×"+s.Bounds.Height,chosen,()=>{m.FeedScreen=s.DeviceName;Save();Render();}).Gap(r:5,b:7));
                }
                main.Children.Add(where);
            }
        }
        var how=V(T(Tr("Good to know"),17,Ink,true),
            T(m.Feed=="instagram"?Tr("Instagram has no auto scroll on its website. When a reel ends, the app presses the “Next” button for you."):
              Tr("TikTok’s own auto scroll is turned on. If your account does not have it, the app presses the “Next” button for you."),14,Sub).Gap(t:9),
            T(m.Feed=="instagram"?Tr("A reel you did not finish opens again in the next break."):Tr("In every break TikTok continues your feed with new recommendations."),14,Sub).Gap(t:9),
            T(Tr("Nothing else is done in your name: no likes, follows or comments."),14,Sub).Gap(t:9),
            T(Tr("Vstan is not affiliated with TikTok, Instagram or Meta. Their terms restrict automation, so you sign in at your own risk. Without the video the warm-up goes on."),14,Sub).Gap(t:9));
        var privacy=V(T(Tr("The sign-in stays on this PC"),17,Ink,true),
            T(Tr("In Microsoft WebView2, the browser built into Windows, separate from Edge and Chrome. It checks addresses with Defender SmartScreen and sends crash and diagnostic data to Microsoft. The app does not read passwords or cookies. The site has no access to the camera or the microphone."),14,Sub).Gap(t:9),
            T(@"%LOCALAPPDATA%\VstanApp\web",13,Blue,true).Gap(t:9),Quiet(Tr("Delete the sign-in data"),ForgetVideo).Align().Gap(t:12));
        return Split(Card(main,20).Top(),V(Card(how),Card(privacy).Gap(t:14)).Top(),0,318,16);
    }
}
}
