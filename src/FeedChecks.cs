#if QA
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Interop;
using static Vstan.Lang;
namespace Vstan {
// Everything here is silent and happens outside of the visible desktop.
internal sealed partial class Shell {
    [DllImport("user32.dll")]static extern bool PrintWindow(IntPtr h,IntPtr dc,uint flags);
    [DllImport("ntdll.dll")]static extern int NtSuspendProcess(IntPtr process);
    const int Far=12000;
    // WPF does not paint outside of the desktop, so its layer is rendered separately and the browser is placed on top.
    static void Photo(Wall v,string path){
        var root=(FrameworkElement)v.Win.Content;
        var pic=new System.Windows.Media.Imaging.RenderTargetBitmap((int)root.ActualWidth,(int)root.ActualHeight,96,96,System.Windows.Media.PixelFormats.Pbgra32);
        pic.Render(root);var enc=new System.Windows.Media.Imaging.PngBitmapEncoder();enc.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(pic));
        using(var m=new MemoryStream()){
            enc.Save(m);using(var whole=new System.Drawing.Bitmap(m))using(var g=System.Drawing.Graphics.FromImage(whole)){
                if(v.Host!=null && v.Host.W>0){
                    var h=new WindowInteropHelper(v.Win).Handle;GetWindowRect(h,out var r);
                    using(var b=new System.Drawing.Bitmap(r.r-r.l,r.b-r.t)){
                        using(var q=System.Drawing.Graphics.FromImage(b)){var dc=q.GetHdc();PrintWindow(h,dc,2);q.ReleaseHdc(dc);}
                        b.MakeTransparent(System.Drawing.Color.FromArgb(255,0,0,0));
                        var o=v.Host.TransformToAncestor(v.Win).Transform(new Point(0,0));var box=new System.Drawing.Rectangle((int)o.X,(int)o.Y,v.Host.W,v.Host.H);
                        g.DrawImage(b,box,box,System.Drawing.GraphicsUnit.Pixel);
                    }
                }
                whole.Save(path,System.Drawing.Imaging.ImageFormat.Png);
            }
        }
    }
    internal void FeedChecks(string[] a){
        // Windows outside of the desktop are treated as covered, which would stop the videos.
        Feed.TestFlags=" --disable-backgrounding-occluded-windows --disable-renderer-backgrounding --disable-features=CalculateNativeWinOcclusion";
        Exception issue=null;
        Application.Current.Dispatcher.BeginInvoke(new Action(async ()=>{
            try{if(a[0]=="mock")await Mock(a[1]);else await Stage(a[0],a.Length>1?a[1]:null);}
            catch(Exception e){issue=e;}
            finally{Application.Current.Shutdown();}
        }));
        Application.Current.Run();
        if(issue!=null)throw issue;
        Console.WriteLine($"Feed OK, the slowest exit of the browser {Player.Slowest:F1} s");
    }
    sealed class Player{internal Feed Feed;internal Window Win;internal Stopwatch Age=Stopwatch.StartNew();
        internal async Task<Dictionary<string,object>> Mark(){
            var js=new JavaScriptSerializer();return js.Deserialize<Dictionary<string,object>>(js.Deserialize<string>(await Feed.Ask("window.mark()")));}
        internal async Task<List<string>> Log()=>((System.Collections.ArrayList)(await Mark())["log"]).Cast<string>().ToList();
        internal async Task End(){
            // The number alone is not enough: a busy computer gives it to another program at once.
            var browser=Running(Feed.BrowserId);Feed.Close();Win.Close();var t=Stopwatch.StartNew();
            while(browser!=null && t.Elapsed.TotalSeconds<30 && !browser.HasExited)await Task.Delay(100);
            if(browser!=null && !browser.HasExited)throw new Exception("The browser is still running");
            Slowest=Math.Max(Slowest,t.Elapsed.TotalSeconds);
        }
        internal static double Slowest;
        internal static Process Running(uint id){try{return id==0?null:Process.GetProcessById((int)id);}catch{return null;}}
    }
    async Task<Player> Play(string query,int w=432,int h=768,string service="tiktok",Action<Feed> before=null,bool sign=false){
        var host=new FeedHost(20,sign);
        var win=new Window{Width=w,Height=h,WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,ShowActivated=false,ShowInTaskbar=false,Left=-Far,Top=0,
            WindowStartupLocation=WindowStartupLocation.Manual,Content=host};
        win.Show();
        for(int i=0;i<60 && (host.Handle==IntPtr.Zero||host.W<40);i++)await Task.Delay(40);
        var f=new Feed(vault.Root,service,50,sign);var p=new Player{Feed=f,Win=win};before?.Invoke(f);
        await f.Open(host,query.StartsWith("http")?query:"https://www.tiktok.com/foryou.html"+query);return p;
    }
    async Task Mock(string folder){
        Feed.TestFolder=Path.GetFullPath(folder);
        var p=await Play("?native=1");
        await Task.Delay(3500);
        Yes(p.Feed.State==FeedState.Playing && p.Feed.Last.Play && p.Feed.Fitted=="432x768=520x784","The player is measured and fills the column: "+p.Feed.Fitted);
        Yes(p.Feed.Sounding && Math.Abs(p.Feed.Last.Loud-.5)<.03 && p.Feed.Who=="user","Sound is on at the chosen volume");
        async Task<double> level(){double v=-1;for(int i=0;i<26;i++){await Task.Delay(100);if(p.Feed.Last.Play)v=p.Feed.Last.Loud;}return v;}
        p.Feed.Quiet(true);double low=await level();p.Feed.Quiet(false);double back=await level();
        Yes(low<.09 && low>.03 && Math.Abs(back-.5)<.03,$"The video is quieter during a phrase ({low:F2}) and returns ({back:F2})");
        await Task.Delay(9000);var log=await p.Log();
        Yes(log.Count>=2 && log.All(l=>l.StartsWith("site ")) && (string)(await p.Mark())["auto"]=="1","The site's own auto scroll is used, nothing is pressed twice: "+string.Join(", ",log));
        await p.End();

        p=await Play("?native=0");await Task.Delay(15500);log=await p.Log();
        Yes(log.Count>=2 && log.Select((l,i)=>l==$"button {i}>{i+1}").All(x=>x),"Otherwise the Next button is pressed once per video: "+string.Join(", ",log));
        p.Feed.Wait(true);await Task.Delay(1200);int at=(int)(await p.Mark())["index"];await Task.Delay(6500);
        Yes(!p.Feed.Last.Play && (int)(await p.Mark())["index"]==at,"A paused feed stays where it is");
        p.Feed.Wait(false);await Task.Delay(1500);Yes(p.Feed.Last.Play,"and continues with the same video");
        p.Feed.Next();await Task.Delay(1500);Yes((int)(await p.Mark())["index"]==at+1,"The next video can be chosen by hand");
        await p.End();

        p=await Play("?native=0&button=0");await Task.Delay(9500);log=await p.Log();
        Yes(log.Count>=1 && log.Select((l,i)=>l==$"scroll {i}>{i+1}").All(x=>x),"Without a button the page is scrolled by one video: "+string.Join(", ",log));await p.End();
        p=await Play("?native=0&clips=c1,photo,c2");await Task.Delay(19500);log=await p.Log();
        Yes(log.Contains("button 0>1") && log.Contains("button 1>2"),"A photo post does not stop the feed: "+string.Join(", ",log));await p.End();
        p=await Play("?native=0&clips=wide,c1,wide",405,720);await Task.Delay(9000);log=await p.Log();
        Yes(p.Feed.State==FeedState.Playing && p.Feed.Fitted=="405x720=493x736" && log.Contains("button 0>1"),"Landscape videos keep the same column: "+p.Feed.Fitted);await p.End();

        // The greeting is spoken while the page is still loading.
        p=await Play("?native=1",before:f=>f.Quiet(true));double first=-1;for(int i=0;i<60 && first<0;i++){await Task.Delay(50);if(p.Feed.Last!=null && p.Feed.Last.Play)first=p.Feed.Last.Loud;}
        Yes(first>0 && first<.09,$"The first video starts quiet during the greeting ({first:F2})");await p.End();
        const string sounds="JSON.stringify([...document.querySelectorAll('audio')].map(a=>[a.muted,Math.round(a.volume*100),a.paused]))";
        p=await Play("?native=0&clips=music,c1");await Task.Delay(2500);string on=await p.Feed.Ask(sounds);p.Feed.Loud(0);await Task.Delay(500);string off=await p.Feed.Ask(sounds);
        p.Feed.Loud(50);p.Feed.Wait(true);await Task.Delay(1200);string hold=await p.Feed.Ask(sounds);p.Feed.Wait(false);await Task.Delay(900);string back2=await p.Feed.Ask(sounds);
        Yes(on.Contains("[false,50,false]") && off.Contains("[true,") && hold.Contains(",true]") && back2.Contains(",false]"),$"Music of photo posts follows the volume and the pause: {on} {off} {hold} {back2}");await p.End();
        p=await Play("?native=0&clips=music,music,c1");for(int i=0;i<90 && p.Feed.State!=FeedState.Playing;i++)await Task.Delay(100);
        Yes(p.Feed.State==FeedState.Playing && p.Feed.Fitted=="432x768=520x784","A feed that begins with photo posts is shown at once");await p.End();
        // A deleted video: its page is loaded, but nothing plays. The ordinary feed gets the same time once more.
        p=await Play("?clips=photo");await Task.Delay(1500);string gone=p.Feed.Opened;p.Feed.Pretend(FeedState.Opening,4);p.Feed.Watch();bool patient=p.Feed.Opened==gone;
        p.Feed.Pretend(FeedState.Opening,11);p.Feed.Watch();bool second=p.Feed.Opened==Feed.Home("tiktok");p.Feed.Pretend(FeedState.Opening,35);p.Feed.Watch();bool still=p.Feed.State==FeedState.Opening;
        p.Feed.Pretend(FeedState.Opening,43);p.Feed.Watch();Yes(patient && second && still && p.Feed.State==FeedState.Failed,"A deleted video is replaced by the ordinary feed, which gets its own time");await p.End();
        p=await Play("?native=0&clips=c1",900,640,sign:true);await Task.Delay(1500);await p.Feed.Ask("window.open('/foryou.html?clips=c2&open=1','pop','width=400,height=400')&&1");await Task.Delay(4000);
        int opened=Application.Current.Windows.OfType<Window>().Count(w=>w.Title.EndsWith(Tr("Sign-in")) && w.Content is FeedHost);
        Yes(opened==1,"A pop-up of the sign-in page belongs to the program");await p.End();
        Yes(!Application.Current.Windows.OfType<Window>().Any(w=>w.Title.EndsWith(Tr("Sign-in"))),"and is closed together with the sign-in window");

        p=await Play("?guest=1");await Task.Delay(8000);
        Yes(p.Feed.State==FeedState.Failed && p.Feed.Problem==Tr("Sign in to {0} once on the “Video” page.","TikTok") && p.Feed.BrowserId!=0,"A sign-in window is not touched: "+p.Feed.Problem);await p.End();
        p=await Play("?native=1");await p.Feed.Ask("localStorage.setItem('auto_scroll','0')");await p.End();
        p=await Play("?native=1");await Task.Delay(7000);
        Yes((string)(await p.Mark())["auto"]=="0" && (await p.Log()).Contains("button 0>1"),"The user's own choice in the site menu is respected");await p.End();

        // A browser that does not answer: the break ends all the same.
        p=await Play("?native=1");await Task.Delay(2500);using(var b=Process.GetProcessById((int)p.Feed.BrowserId))NtSuspendProcess(b.Handle);
        var held=Stopwatch.StartNew();p.Feed.Close();double back3=held.Elapsed.TotalSeconds;await p.End();
        Yes(back3<6,$"A frozen browser holds the program for {back3:F1} s only");
        // A stuck browser is imitated with a renamed system tool. Another program with the same number is not touched.
        foreach(bool browser in new[]{true,false}){
            string tool=Path.Combine(Check.folder,browser?"msedgewebview2.exe":"other.exe");File.Copy(Path.Combine(Environment.SystemDirectory,"PING.EXE"),tool,true);
            using(var stuck=Process.Start(new ProcessStartInfo(tool,"-n 60 127.0.0.1"){UseShellExecute=false,CreateNoWindow=true})){
                Feed.Sweep((uint)stuck.Id,2);await Task.Delay(4500);bool ended=stuck.HasExited;if(!ended)stuck.Kill();stuck.WaitForExit();
                if(ended!=browser)throw new Exception("Sweep "+browser+" "+ended);
            }
        }
        Yes(true,"A stuck browser is ended after the break, other programs are not touched");
        Feed.TestFolder=null;string flags=Feed.TestFlags;Feed.TestFlags+=" --host-resolver-rules=\"MAP * ~NOTFOUND\"";
        p=await Play("");for(int i=0;i<60 && p.Feed.State!=FeedState.Failed;i++)await Task.Delay(100);
        Yes(p.Feed.State==FeedState.Failed && p.Feed.Problem==Tr("{0} did not open. Check your internet connection.","TikTok"),"No connection: "+p.Feed.Problem);await p.End();Feed.TestFlags=flags;
        Yes(Feed.Belongs("https://www.tiktok.com/@a/video/1","tiktok") && !Feed.Belongs("https://tiktok.com.example.org/","tiktok") && !Feed.Belongs("https://example.org/","tiktok") && !Feed.Belongs("http://www.tiktok.com/","tiktok"),"A break never leaves the chosen site");
    }
    // The real break window with the real site, as a guest. The person in front of the camera is simulated.
    async Task Stage(string service,string folder){
        // An address instead of a folder replaces the remembered video.
        if(folder!=null && folder.StartsWith("http"))state.More.FeedMark=folder;
        else if(folder!=null){Feed.TestFolder=Path.GetFullPath(folder);state.More.FeedMark="https://www.tiktok.com/foryou.html?native=1";}
        state.Profile=new Calibration{DeviceId="test-only",Label="test",StandY=.24,StandHip=.69,SitY=.72,StandWidth=.25,SitWidth=.5,Aspect=1.77};
        state.More.Feed=service;state.More.FeedVolume=50;staged=true;
        SetupMotion();breaking=true;session=Planner.Warmup(state,today,new Random(8),DateTime.Now);flow=new Flow(session){Closed=Finished};
        lastCapture=lastSeen=Now;last=Now;fake=1000;
        Reposition();var age=Stopwatch.StartNew();int shots=0;string seen="";bool away=false;
        while(age.Elapsed.TotalSeconds<34 && breaking){
            await Task.Delay(180);double t=age.Elapsed.TotalSeconds;away=t>17&&t<28;
            if(t>2 && !away){flow.Confirm(Now,"");lastCapture=Now;}else if(away)flow.Proof.Gap("lost");
            if(breaking){last=Now;BreakTick(.18);}
            string now=(feed==null?"no feed "+feedProblem:feed.State+" "+feed.Problem+" play="+feed.Last?.Play+" waits="+feed.Waiting+" fitted="+feed.Fitted+(feed.State==FeedState.Playing?" sound="+feed.Sounding+" "+feed.Last.Loud.ToString("F1"):""));
            if(now!=seen){seen=now;Console.WriteLine($"  [{t,4:F1}] {now}");}
            if(shots==0&&t>1||shots==1&&t>12||shots==2&&t>26.5||shots==3&&t>32){
                shots++;foreach(var w in walls)Photo(w,Path.Combine(Check.folder,$"stage_{service}_{shots}_{(w.Main?"main":"side")}.png"));
            }
        }
        Yes(walls.Count>0,"The break is still open");var browser=Player.Running(feed?.BrowserId??0);
        EndBreak(false);var c=Stopwatch.StartNew();
        while(browser!=null && c.Elapsed.TotalSeconds<30 && !browser.HasExited)await Task.Delay(100);
        Yes(feed==null && walls.Count==0 && (browser==null||browser.HasExited),$"After the break the browser is gone in {c.Elapsed.TotalSeconds:F1} s");
        Console.WriteLine("  next time: "+(state.More.FeedMark==""?"new videos":"the unfinished one")+", size "+state.More.FeedFit);
    }
}
}
#endif
