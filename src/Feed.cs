using System;
using System.IO;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Net.NetworkInformation;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Interop;
using Microsoft.Web.WebView2.Core;
using static Vstan.Lang;
namespace Vstan {
// WebView2 is a part of Windows 11. Its small managed library travels inside the EXE.
internal static class WebParts {
    const string Core="Microsoft.Web.WebView2.Core";
    static bool ready;
    internal static void Attach(){
        AppDomain.CurrentDomain.AssemblyResolve+=(s,e)=>{
            if(new AssemblyName(e.Name).Name!=Core)return null;
            using(var r=Assets.Get(Core+".dll"))using(var m=new MemoryStream()){r.CopyTo(m);return Assembly.Load(m.ToArray());}
        };
    }
    // The native loader has to be a real file. It is written once next to the user data.
    internal static void Loader(string root){
        if(ready)return;
        string dir=Path.Combine(root,"loader"),file=Path.Combine(dir,"WebView2Loader.dll");
        using(var r=Assets.Get("WebView2Loader.dll"))using(var m=new MemoryStream()){
            r.CopyTo(m);var own=m.ToArray();
            if(!File.Exists(file) || !File.ReadAllBytes(file).SequenceEqual(own)){Directory.CreateDirectory(dir);File.WriteAllBytes(file,own);}
        }
        CoreWebView2Environment.SetLoaderDllFolderPath(dir);ready=true;
    }
}
// A plain child window. Whatever the browser draws outside of it is cut off by Windows.
internal sealed class FeedHost : HwndHost {
    [DllImport("user32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
    static extern IntPtr CreateWindowEx(int ex,string cls,string name,int style,int x,int y,int w,int h,IntPtr parent,IntPtr menu,IntPtr inst,IntPtr param);
    [DllImport("user32.dll")]static extern bool DestroyWindow(IntPtr h);
    [DllImport("user32.dll")]static extern bool GetClientRect(IntPtr h,out Box r);
    [DllImport("user32.dll")]static extern int SetWindowRgn(IntPtr h,IntPtr region,bool redraw);
    [DllImport("gdi32.dll")]static extern IntPtr CreateRoundRectRgn(int l,int t,int r,int b,int w,int h);
    [StructLayout(LayoutKind.Sequential)]struct Box{public int L,T,R,B;}
    readonly double radius;
    bool open;
    internal int W,H;
    internal Action Sized;
    internal FeedHost(double corner=0,bool shown=false){radius=corner;open=shown;}
    // A hidden window would not get its size, so the area is cut to nothing while the page is loading.
    internal void Reveal(bool on){if(open==on)return;open=on;Cut();}
    void Cut(){
        if(Handle==IntPtr.Zero)return;
        if(!open){SetWindowRgn(Handle,CreateRoundRectRgn(0,0,0,0,0,0),true);return;}
        if(radius<=0 || W<1){SetWindowRgn(Handle,IntPtr.Zero,true);return;}
        double k=PresentationSource.FromVisual(this)?.CompositionTarget?.TransformToDevice.M11??1;
        int d=(int)Math.Round(radius*2*k);SetWindowRgn(Handle,CreateRoundRectRgn(0,0,W+1,H+1,d,d),true);
    }
    protected override HandleRef BuildWindowCore(HandleRef parent){
        // WS_CHILD | WS_VISIBLE | WS_CLIPCHILDREN | WS_CLIPSIBLINGS
        return new HandleRef(this,CreateWindowEx(0,"static","",0x56000000,0,0,16,16,parent.Handle,IntPtr.Zero,IntPtr.Zero,IntPtr.Zero));
    }
    protected override void DestroyWindowCore(HandleRef h)=>DestroyWindow(h.Handle);
    protected override void OnWindowPositionChanged(Rect r){
        base.OnWindowPositionChanged(r);
        if(Handle==IntPtr.Zero || !GetClientRect(Handle,out var b))return;
        if(b.R==W && b.B==H)return;
        W=b.R;H=b.B;Cut();Sized?.Invoke();
    }
}
internal enum FeedState { Closed, Opening, Playing, Failed }
internal sealed class FeedReport {
    internal bool Play,Blocked,Ready;
    internal double X,Y,W,H,Vw,Vh,Part,Loud;
    internal string Url="",Who="";
}
// One browser view for the time of a break or a sign-in. Closing it ends all browser processes.
internal sealed class Feed {
#if QA
    internal static bool Mute;             // automated checks are silent
    internal static string TestFlags="",TestFolder;
    internal Task<string> Ask(string script)=>web.ExecuteScriptAsync(script);
    internal bool Sounding=>web.IsDocumentPlayingAudio;
    internal void Pretend(FeedState s,double seconds=60){State=s;late=seconds;}
    internal string Opened=>opened;
    double late;
#endif
    internal static string Label(string service)=>service=="tiktok"?"TikTok":service=="instagram"?"Instagram Reels":Tr("No video");
    internal static string Home(string service)=>service=="tiktok"?"https://www.tiktok.com/foryou":"https://www.instagram.com/reels/";
    internal static string SignIn(string service)=>service=="tiktok"?"https://www.tiktok.com/login":"https://www.instagram.com/accounts/login/";
    // During a break only the site itself is allowed. Signing in may lead through another service.
    internal static bool Belongs(string url,string service,bool signing=false){
        if(!Uri.TryCreate(url,UriKind.Absolute,out var u))return false;
        if(u.Scheme=="about")return true;
        string d=service=="tiktok"?"tiktok.com":"instagram.com";
        return u.Scheme=="https" && (signing || u.Host.Equals(d,StringComparison.OrdinalIgnoreCase) || u.Host.EndsWith("."+d,StringComparison.OrdinalIgnoreCase));
    }
    readonly string root,service;
    readonly bool signing;
    FeedHost host;
    CoreWebView2Environment env;
    CoreWebView2Controller ctl;
    CoreWebView2 web;
    readonly List<Window> popups=new List<Window>();
    string opened="";
    bool closed,fitted,shown,quiet,wait,again;
    int volume,tries,viewW,viewH,shiftX,shiftY;
    readonly Stopwatch age=Stopwatch.StartNew();
    double playedAt=-1,fitAt=-1,readyAt=-1,askedAt;
    int same;string before="";
    internal string Fitted="";              // the size of the page that matched the column last time
    internal FeedState State=FeedState.Closed;
    internal string Problem="";
    internal FeedReport Last;
    internal Action Changed,Escape;
    internal string Who="";                // user, guest or empty until the page answers
    internal string Site="";               // the address in the sign-in window, there is no address bar
    static string HostOf(string url)=>Uri.TryCreate(url,UriKind.Absolute,out var u)?u.IdnHost:"";
    internal uint BrowserId{get;private set;}
    internal Feed(string dataRoot,string which,int loudness,bool signIn=false){root=Path.Combine(dataRoot,"web");service=which;volume=loudness;signing=signIn;}

    static int alive;                      // feeds that are open now
    internal async Task Open(FeedHost place,string start){
        alive++;host=place;State=FeedState.Opening;Changed?.Invoke();
        try{
            if(!NetworkInterface.GetIsNetworkAvailable()){Fail(Tr("There is no internet connection."));return;}
            WebParts.Loader(root);
            string flags="--autoplay-policy=no-user-gesture-required";
#if QA
            flags+=TestFlags;
#endif
            var options=new CoreWebView2EnvironmentOptions(flags);
            var e=await CoreWebView2Environment.CreateAsync(null,Path.Combine(root,"profile"),options);
            if(closed)return;
            env=e;
            var c=await e.CreateCoreWebView2ControllerAsync(host.Handle);
            BrowserId=c.CoreWebView2.BrowserProcessId;
            if(closed){Sweep(BrowserId);c.Close();return;}
            ctl=c;web=c.CoreWebView2;
            ctl.DefaultBackgroundColor=System.Drawing.Color.FromArgb(255,16,24,38);
            ctl.AcceleratorKeyPressed+=(s,a)=>{
                if(a.VirtualKey==0x1B && (a.KeyEventKind==CoreWebView2KeyEventKind.KeyDown||a.KeyEventKind==CoreWebView2KeyEventKind.SystemKeyDown) && Escape!=null){
                    a.Handled=true;host.Dispatcher.BeginInvoke(new Action(()=>Escape?.Invoke()));
                }
            };
#if QA
            web.IsMuted=Mute;
            if(TestFolder!=null)web.SetVirtualHostNameToFolderMapping("www.tiktok.com",TestFolder,CoreWebView2HostResourceAccessKind.Allow);
#endif
            var set=web.Settings;
            set.AreDevToolsEnabled=false;set.IsStatusBarEnabled=false;set.AreHostObjectsAllowed=false;
            set.IsPasswordAutosaveEnabled=false;set.IsGeneralAutofillEnabled=false;
            if(!signing){set.AreDefaultContextMenusEnabled=false;set.AreBrowserAcceleratorKeysEnabled=false;set.IsZoomControlEnabled=false;set.AreDefaultScriptDialogsEnabled=false;}
            web.PermissionRequested+=(s,a)=>{a.State=CoreWebView2PermissionState.Deny;a.Handled=true;};
            web.DownloadStarting+=(s,a)=>a.Cancel=true;
            web.LaunchingExternalUriScheme+=(s,a)=>a.Cancel=true;
            // The break shows the feed only. Sign-in through another service may open its own window.
            web.NavigationStarting+=(s,a)=>{if(!Belongs(a.Uri,service,signing))a.Cancel=true;};
            web.NewWindowRequested+=OnPopup;
            if(signing)web.SourceChanged+=(s,a)=>{if(web==null)return;Site=HostOf(web.Source);Changed?.Invoke();};
            web.NavigationCompleted+=(s,a)=>{
                if(!a.IsSuccess && a.WebErrorStatus!=CoreWebView2WebErrorStatus.OperationCanceled && a.WebErrorStatus!=CoreWebView2WebErrorStatus.ConnectionAborted && Last==null)
                    Fail(a.WebErrorStatus==CoreWebView2WebErrorStatus.HostNameNotResolved||a.WebErrorStatus==CoreWebView2WebErrorStatus.Disconnected||a.WebErrorStatus==CoreWebView2WebErrorStatus.CannotConnect||a.WebErrorStatus==CoreWebView2WebErrorStatus.Timeout?
                        Tr("{0} did not open. Check your internet connection.",Label(service)):Tr("{0} is not available right now.",Label(service)));
            };
            web.ProcessFailed+=(s,a)=>{if(a.ProcessFailedKind==CoreWebView2ProcessFailedKind.BrowserProcessExited||a.ProcessFailedKind==CoreWebView2ProcessFailedKind.RenderProcessExited)Fail(Tr("The video has stopped."));};
            web.WebMessageReceived+=OnMessage;
            host.Sized=Place;
            await web.AddScriptToExecuteOnDocumentCreatedAsync(Assets.Read("feed.js").Replace("__ACTIVE__",signing?"false":"true")
                .Replace("__VOLUME__",(volume/100d).ToString("0.00",CultureInfo.InvariantCulture)));
            if(closed)return;
            Place();ctl.IsVisible=true;web.IsMuted=web.IsMuted||(!signing&&volume==0);
            opened=Belongs(start,service,signing)?start:Home(service);web.Navigate(opened);
        }catch(WebView2RuntimeNotFoundException){Fail(Tr("Windows is missing the WebView2 component."));}
        catch(Exception x){Fail(Tr("The video did not start. Code {0}.",x.HResult.ToString("X8")));}
    }
    // Signing in through another service opens a second page. It lives in a window of this program and is closed with it.
    async void OnPopup(object s,CoreWebView2NewWindowRequestedEventArgs a){
        a.Handled=true;
        if(!signing || env==null || !Belongs(a.Uri,service,true))return;
        var later=a.GetDeferral();
        try{
            var place=new FeedHost(0,true);
            var w=new Window{Title=Tr("Vstan")+"  •  "+Tr("Sign-in"),Width=600,Height=740,Owner=Window.GetWindow(host),WindowStartupLocation=WindowStartupLocation.CenterOwner,ShowInTaskbar=false,Content=place};
            CoreWebView2Controller c=null;popups.Add(w);
            w.Closed+=(o,e)=>{popups.Remove(w);place.Sized=null;try{c?.Close();}catch{}place.Dispose();};
            w.Show();
            for(int i=0;i<60 && (place.Handle==IntPtr.Zero||place.W<40);i++)await Task.Delay(40);
            if(closed || env==null || !popups.Contains(w))return;
            c=await env.CreateCoreWebView2ControllerAsync(place.Handle);
            if(closed || !popups.Contains(w)){c.Close();return;}
            void fill(){try{c.Bounds=new System.Drawing.Rectangle(0,0,Math.Max(1,place.W),Math.Max(1,place.H));}catch{}}
            place.Sized=fill;fill();
            c.CoreWebView2.SourceChanged+=(o,e)=>{string at=HostOf(c.CoreWebView2.Source);w.Title=(at==""?Tr("Vstan"):at)+"  •  "+Tr("Sign-in");};
            c.CoreWebView2.NavigationStarting+=(o,e)=>{if(!Belongs(e.Uri,service,true))e.Cancel=true;};
            c.CoreWebView2.PermissionRequested+=(o,e)=>{e.State=CoreWebView2PermissionState.Deny;e.Handled=true;};
            c.CoreWebView2.DownloadStarting+=(o,e)=>e.Cancel=true;
            c.CoreWebView2.LaunchingExternalUriScheme+=(o,e)=>e.Cancel=true;
            c.CoreWebView2.WindowCloseRequested+=(o,e)=>w.Close();
            // A third window (help, terms) would stay after the sign-in and keep the browser running.
            c.CoreWebView2.NewWindowRequested+=(o,e)=>e.Handled=true;
            a.NewWindow=c.CoreWebView2;
        }catch{}finally{later.Complete();}
    }
    void OnMessage(object s,CoreWebView2WebMessageReceivedEventArgs a){
        if(closed || !Belongs(a.Source,service))return;
        try{
            var m=new JavaScriptSerializer().Deserialize<Dictionary<string,object>>(a.WebMessageAsJson);
            double n(string k)=>m.TryGetValue(k,out var v)&&v!=null?Convert.ToDouble(v,CultureInfo.InvariantCulture):0;
            bool b(string k)=>m.TryGetValue(k,out var v)&&v is bool q&&q;
            string t(string k)=>m.TryGetValue(k,out var v)?v as string??"":"";
            // A new page knows nothing about the phrase that is being spoken or about an empty room.
            if(b("hello")){Tell();return;}
            Last=new FeedReport{Play=b("play"),Blocked=b("blocked"),Ready=b("ready"),X=n("x"),Y=n("y"),W=n("w"),H=n("h"),Vw=n("vw"),Vh=n("vh"),Part=n("part"),Loud=n("loud"),Url=t("url"),Who=t("who")};
        }catch{return;}
        bool news=Last.Who!="" && Last.Who!=Who;if(news)Who=Last.Who;
        if(signing){if(news)Changed?.Invoke();return;}
        if(news && shown)Changed?.Invoke();
        if(Last.Blocked){
            // The site covers the feed with its own window. Nothing is clicked on behalf of the user.
            if(age.Elapsed.TotalSeconds>5)Fail(Last.Who!="user"?Tr("Sign in to {0} once on the “Video” page.",Label(service)):Tr("{0} is asking for confirmation. Open the “Video” page.",Label(service)));
            return;
        }
        if(Last.Play && playedAt<0)playedAt=age.Elapsed.TotalSeconds;
        if(!Last.Ready)readyAt=-1;else if(readyAt<0)readyAt=age.Elapsed.TotalSeconds;
        Fit();
        if(!shown && playedAt>=0 && (fitted || age.Elapsed.TotalSeconds-playedAt>6)){shown=true;State=FeedState.Playing;host.Reveal(true);Changed?.Invoke();}
    }
    // Called by the session timer. A page that never answers must not leave an empty column.
    internal void Watch(){
        double waited=age.Elapsed.TotalSeconds;
#if QA
        waited+=late;
#endif
        if(closed || signing || State!=FeedState.Opening)return;
        // The remembered video may have been deleted. When its page is loaded and stays silent, the ordinary feed gets a chance.
        if(readyAt>=0 && waited-readyAt>8 && !again && playedAt<0 && web!=null && opened!=Home(service)){again=true;askedAt=waited;readyAt=-1;opened=Home(service);try{web.Navigate(opened);}catch{}}
        if(waited-Math.Max(askedAt,playedAt)>28)Fail(Tr("{0} did not start playing.",Label(service)));
    }
    // The page is laid out by the site. We only choose its size, so that the player matches the column,
    // and shift the page behind the column. No styles or class names of the site are used.
    void Fit(){
        if(ctl==null || host.W<40 || Last.W<60 || Last.H<60)return;
        double k=ctl.RasterizationScale,cw=host.W/k,ch=host.H/k,now=age.Elapsed.TotalSeconds;
        if(Math.Abs(Last.Vw-viewW/k)>3 || Math.Abs(Last.Vh-viewH/k)>3){same=0;return;}    // an answer for the previous size
        // The site rearranges itself with a delay and moves the player while scrolling. Only a still picture is measured.
        string seen=$"{Last.X:F0} {Last.Y:F0} {Last.W:F0} {Last.H:F0}";
        same=seen==before?same+1:0;before=seen;
        if(same<2 || now-fitAt<.9)return;
        // TikTok fills any size. Instagram keeps 9:16, so its player has to cover the column. Wide videos fit by width.
        double ratio=Last.W/Last.H;bool wide=ratio>.64;
        double fw=wide?cw:Math.Max(cw,ch*ratio),fh=fw/ratio;
        bool match=Math.Abs(Last.W-cw)<=3 && Math.Abs(Last.H-ch)<=3 || tries>0 && Math.Abs(Last.W-fw)<=3;
        if(!match && !(fitted&&wide) && tries<6){
            double tw=tries==0?cw:fw,th=tries==0?ch:fh;
            int w=(int)Math.Round(Math.Max(cw,Math.Min(cw*2.4,Last.Vw+tw-Last.W))*k),h=(int)Math.Round(Math.Max(ch,Math.Min(ch*1.7,Last.Vh+th-Last.H))*k);
            tries++;
            if(w!=viewW || h!=viewH){viewW=w;viewH=h;same=0;fitAt=now;Bounds();return;}
        }
        if(match && !fitted){fitted=true;Fitted=$"{host.W}x{host.H}={viewW}x{viewH}";}
        int x=(int)Math.Round((cw/2-(Last.X+Last.W/2))*k),y=(int)Math.Round((ch/2-(Last.Y+Last.H/2))*k);
        // Never uncover the empty space around the page.
        x=Math.Max(host.W-viewW,Math.Min(0,x));y=Math.Max(host.H-viewH,Math.Min(0,y));
        if(Math.Abs(x-shiftX)>1 || Math.Abs(y-shiftY)>1){shiftX=x;shiftY=y;Bounds();}
    }
    void Place(){
        if(ctl==null || host.W<1)return;
        double k=ctl.RasterizationScale;
        // The margins of the page around the player. This is only the first guess, the result is measured.
        viewW=host.W+(signing?0:(int)((service=="tiktok"?88:153)*k));viewH=host.H+(signing?0:(int)((service=="tiktok"?16:84)*k));
        if(Fitted.StartsWith($"{host.W}x{host.H}=")){
            var v=Fitted.Substring(Fitted.IndexOf('=')+1).Split('x');
            if(v.Length==2 && int.TryParse(v[0],out int w) && int.TryParse(v[1],out int h) && w>=host.W && h>=host.H && w<=host.W*2.5 && h<=host.H*1.8){viewW=w;viewH=h;}
        }
        shiftX=shiftY=0;fitted=false;tries=0;same=0;fitAt=age.Elapsed.TotalSeconds;Bounds();
    }
    void Bounds(){try{ctl.Bounds=new System.Drawing.Rectangle(shiftX,shiftY,Math.Max(viewW,1),Math.Max(viewH,1));}catch{}}
    void Send(string json){try{web?.PostWebMessageAsJson(json);}catch{}}
    internal void Quiet(bool on){if(on==quiet)return;quiet=on;Send(on?"{\"quiet\":true}":"{\"quiet\":false}");}
    internal void Wait(bool on){if(on==wait)return;wait=on;Send(on?"{\"wait\":true}":"{\"wait\":false}");}
    void Tell()=>Send("{\"quiet\":"+(quiet?"true":"false")+",\"wait\":"+(wait?"true":"false")+",\"volume\":"+(volume/100d).ToString("0.00",CultureInfo.InvariantCulture)+"}");
    internal void Loud(int v){
        volume=v;Tell();
#if QA
        if(Mute)return;
#endif
        try{if(web!=null)web.IsMuted=v==0;}catch{}
    }
    internal void Next()=>Send("{\"next\":true}");
    internal bool Waiting=>wait;
    // Where to continue in the next break. A half-watched Reel is opened again, a finished one is not.
    // The same one is not opened twice, otherwise a long or deleted video would return in every break.
    internal string Mark=>service=="instagram" && Last!=null && Last.Part>0 && Last.Part<.7 && Last.Url!=opened && Last.Url.StartsWith("https://www.instagram.com/reels/") && Last.Url.Length>36?Last.Url:"";
    void Fail(string why){
        if(closed)return;
        Problem=why;Stop();State=FeedState.Failed;Changed?.Invoke();
    }
    void Stop(){
        var c=ctl;ctl=null;
        foreach(var w in popups.ToArray())try{w.Close();}catch{}
        try{if(web!=null)web.IsMuted=true;}catch{}
        web=null;env=null;
        if(!signing)host?.Reveal(false);
        // Closing waits for the browser. One that does not answer is ended from another thread, otherwise even Esc would wait for it.
        uint id=BrowserId;
        using(new System.Threading.Timer(_=>End(id),null,signing?System.Threading.Timeout.Infinite:3000,System.Threading.Timeout.Infinite))try{c?.Close();}catch{}
    }
    static void End(uint id){try{using(var p=Process.GetProcessById((int)id))if(p.ProcessName=="msedgewebview2")p.Kill();}catch{}}
    internal void Close(){
        if(closed)return;
        closed=true;if(host!=null)alive--;
        Sweep(BrowserId);Stop();State=FeedState.Closed;Changed=null;Escape=null;
        if(host!=null)host.Sized=null;
    }
    // The browser normally ends by itself within seconds. A stuck one must not stay in the memory during work.
    internal static async void Sweep(uint id,int patience=90){
        if(id==0)return;
        try{
            using(var p=Process.GetProcessById((int)id)){
                for(int i=0;i<patience && !p.HasExited;i++)await Task.Delay(1000);
                // The next break may already use the same process. Then it is checked again after that break.
                if(!p.HasExited && alive==0 && p.ProcessName=="msedgewebview2")p.Kill();
            }
        }catch{}
    }
}
}
