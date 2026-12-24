using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.IO.Compression;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Diagnostics;
using Windows.AI.MachineLearning;
using Windows.Storage.Streams;
using Windows.Graphics.Imaging;
using Windows.Media.Capture;
using Windows.Media.Capture.Frames;
using Windows.Media.MediaProperties;
using Windows.Devices.Enumeration;
using System.Windows.Media.Imaging;
using System.Windows.Media;
using static Vstan.Lang;

namespace Vstan {
internal static class Assets {
    internal static Stream Get(string file) => typeof(Assets).Assembly.GetManifestResourceStream(file) ?? throw new FileNotFoundException(file);
    internal static string Read(string file) { using(var r=new StreamReader(Get(file))) return r.ReadToEnd(); }
}

// Frame positions are normalized to the original (unpadded) camera frame.
// Only a handful of medians from calibration are persisted, never the image or landmarks.
internal sealed class Body {
    internal float[] Points;
    internal double Shoulder, Center, Width, Hip, HipX, Height, Aspect;
    internal bool Upper, Pelvis, Folded, Traceable, OnlyRaisedKnee, Empty, TorsoVisible, Glimpse, HipsSeen, HipGlimpse;
    internal bool GoodStandingView => Upper && Pelvis && !Folded && Shoulder < .68 && Shoulder > .025;
    internal static Body Read(float[] points, int w, int h) {
        var b=new Body { Points=(float[])points.Clone(),Aspect=(double)w/h };
        double sz=Math.Max(w,h);
        for(int i=0;i<17;i++) {
            b.Points[3*i]=(float)((points[3*i]*sz-(sz-h)*.5)/h);
            b.Points[3*i+1]=(float)((points[3*i+1]*sz-(sz-w)*.5)/w);
        }
        double x(int i)=>b.Points[i*3+1];
        double y(int i)=>b.Points[i*3];
        double p(int i)=>x(i)>.008 && x(i)<.992 && y(i)>.004 && y(i)<.996 ? b.Points[i*3+2] : 0;
        b.Shoulder=(y(5)+y(6))*.5; b.Center=(x(5)+x(6))*.5;
        b.Width=Math.Abs(x(5)-x(6)); b.Hip=(y(11)+y(12))*.5;
        b.HipX=(x(11)+x(12))*.5; b.Height=b.Hip-b.Shoulder;
        bool shoulders=b.Width>.046 && b.Width<.90
                && Math.Abs(y(5)-y(6))<Math.Max(.085,b.Width*b.Aspect*.55);
        bool hips=b.Hip<.975 && b.Height>.13
                 && b.Height<.84 && b.Height/(b.Width*b.Aspect)>.68 && b.Height/(b.Width*b.Aspect)<3.05
                 && Math.Abs(b.HipX-b.Center)*b.Aspect<b.Height*.52;
        double loS=Math.Min(p(5),p(6)),avgS=(p(5)+p(6))*.5;
        double loH=Math.Min(p(11),p(12)),avgH=(p(11)+p(12))*.5;
        b.Upper=shoulders && loS>.20 && avgS>.30;
        b.Pelvis=hips && loH>.17 && avgH>.275;
        // A single lower-confidence joint can be followed for a moment, never acquired.
        b.Traceable=shoulders && hips && loS>.115 && loH>.105 && avgS>.245 && avgH>.225
                    && (b.Upper || b.Pelvis);
        b.Empty=avgS<.105 && avgH<.105;
        b.Glimpse=Math.Max(p(5),p(6))>.28;
        b.HipsSeen=loH>.17 && avgH>.275;
        b.HipGlimpse=Math.Max(p(11),p(12))>.32;
        b.TorsoVisible=loS>.20 && avgS>.26 && loH>.17 && avgH>.275 && (avgH>.36 || avgS>.30) &&
            Math.Abs(y(5)-y(6))<.08 && Math.Abs(y(11)-y(12))<.09 &&
            Math.Abs(b.HipX-b.Center)*b.Aspect<b.Height*.38;
        // A visible horizontal thigh is evidence against standing. When the picture ends above the knees,
        // the model may still put them at its lower edge. Such a knee proves nothing.
        int seen=0, bent=0;
        for(int i=11;i<=12;i++) if(p(i)>.22 && p(i+2)>.28) {
            bool level=y(i+2)-y(i)<b.Height*.39;
            if(level && y(i+2)>.93)continue;
            seen++; if(level) bent++;
        }
        b.Folded=seen>0 && seen==bent;
        b.OnlyRaisedKnee=seen==1 && bent==1;
        return b;
    }
}
public sealed class Calibration {
    public string DeviceId="", Label="";
    public double SitY,StandY,StandHip,StandWidth,SitWidth,Aspect;
    public string Date="";
    public bool Valid() => StandY>.02 && StandY<.67 && SitY-StandY>=.085 && StandHip-StandY>.127 && StandHip<.98 &&
                 StandWidth>.045 && SitWidth>.045 && Aspect>.45 && Aspect<3.0 && !string.IsNullOrEmpty(DeviceId);
    internal string Classify(Body b)=>ReadPose(b,false).Reason;
    // A movement may bend the trunk, lower the body or lift the shoulders above the picture.
    internal Reading ReadPose(Body b,bool moving,Allow allow){
        var r=ReadPose(b,moving);
        if(!moving || r.Reason=="" || b==null || b.Empty || !Valid() || Math.Abs(b.Aspect-Aspect)>.18)return r;
        double h=StandHip-StandY,gap=SitY-StandY,down=b.Shoulder-StandY,hips=b.Hip-StandHip;
        // Two horizontal thighs belong to a person who sits, whatever the height of the shoulders is.
        if(b.Folded && !b.OnlyRaisedKnee)return r;
        // Both shoulders are at the standing height and at the calibrated distance. Nobody sits like that, even if
        // raised arms or a step hide the pelvis or confuse its position.
        bool up=(allow&Allow.Rise)!=0,low=(allow&Allow.Dip)!=0;
        // A step back lowers the shoulders and the pelvis together, the trunk stays upright. It moves the body away from the
        // camera, so the shoulders do not get wider. A pelvis that was calibrated near the lower edge may leave the picture.
        bool apart=low && (b.Pelvis?hips<h*.27+.025 && b.Height*StandWidth>b.Width*h*.85:StandHip>.88 && b.Hip>.94 && b.Width<StandWidth*1.1);
        double lowest=apart?h*.4:low && b.Width<StandWidth*1.1?h*.34:Math.Min(gap*.5,h*(low?.34:.2));
        if((up||low) && b.Upper && down>-(up?h*.3+.03:.03) && down<lowest && b.Width>StandWidth*(up||apart?.6:.74) &&
           b.Width<StandWidth*(up?1.55:1.42) && b.Width<Math.Max(SitWidth*.85,StandWidth*1.05))return Reading.Clear;
        // The rest is provisional. Proof accepts it only when the calibrated position follows soon.
        // Somebody who walks up to the computer is much larger in the picture and does not count.
        bool rise=up && b.HipGlimpse && hips<h*.1+.012 && hips>-(h*.34+.03) && down<h*.06+.012 && down>-(h*.5+.03) && b.Width<StandWidth*(low?1.95:1.5);
        // Seen from the front, the head or an arm hides a shoulder in a bend, so both points may come very close to each other.
        bool dip=low && b.Glimpse && down>-.05 && down<h*.92 && b.Width>StandWidth*.15 && b.Width<StandWidth*1.95
            && !(b.HipsSeen && hips>h*.42);
        return rise||dip?Reading.Bend:r;
    }
    internal Reading ReadPose(Body b,bool moving){
        if(b==null || b.Empty)return Reading.Stop(Tr("Come back into the picture, facing the camera"));
        if(!Valid() || Math.Abs(b.Aspect-Aspect)>.18)return Reading.Stop(Tr("Set up the camera again"));
        double gap=SitY-StandY, h=StandHip-StandY, down=b.Shoulder-StandY, hips=b.Hip-StandHip;
        // A raised shoulder changes the measured trunk length. The pelvis remains
        // near its own standing anchor. Sitting lowers both landmarks together.
        if((b.Upper && down>=gap*.73) || (b.Folded && !b.OnlyRaisedKnee) ||
           (b.Pelvis && hips>Math.Min(.18,Math.Min(h*.27+.025,gap*.62+.023))))
            return Reading.Stop(Tr("Stand where you did the calibration"));
        bool anchored=Math.Abs(hips)<h*.165+.018 && down<h*.18+.018 && down>-(h*.29+.026)
            && b.Width>StandWidth*.70 && b.Width<StandWidth*1.31 && b.Height>h*.74 && b.Height<h*1.32;
        // A swinging arm can make the model put *both* shoulder points on one
        // side for a frame or two. Require a fully visible, upright torso and
        // an independent clear reading on either side. An upward movement is
        // allowed further from the anchor than a drop toward the sitting pose.
        if(moving && b.TorsoVisible && !b.Folded && b.Width<StandWidth*.55 &&
           hips<h*.09+.016 && hips>-(h*.24+.008) && down>-(h*.24+.01) &&
           down<Math.Min(gap*.4,h*.11+.01) &&
           Math.Abs(b.Height-h)<h*.15)
            return Reading.Narrow;
        // A pelvis that was calibrated near the lower edge easily leaves the picture. Then the shoulders confirm the place alone:
        // nobody on a chair has them at the same height and of the same width.
        if(b.Upper && !b.Pelvis && StandHip>.9 && b.Hip>.93 && Math.Abs(down)<h*.14 && b.Width>StandWidth*.78 && b.Width<StandWidth*1.2)return Reading.Clear;
        bool flicker=!b.Upper || !b.Pelvis;
        if(flicker && !(moving && b.Traceable && anchored))
            return Reading.Unclear(!b.Upper?Tr("Show both shoulders"):Tr("Step back so your hips are visible"));
        if(b.Width>StandWidth*1.52 || b.Height>h*1.49)return Reading.Stop(Tr("One more step back"));
        // A swinging arm may confuse the model for a frame or two. A person who really is that far away stays small.
        if(b.Width<StandWidth*.50 || b.Height<h*.54)return moving?Reading.Unclear(Tr("A little closer to the camera")):Reading.Stop(Tr("A little closer to the camera"));
        if(hips<-.185 || b.Shoulder<Math.Max(.012,StandY-.20))return Reading.Stop(Tr("Go back to where you did the calibration"));
        if(StandWidth<SitWidth*.76 && b.Width>SitWidth*.91)return Reading.Stop(Tr("Take a step away from the desk"));
        // With a camera above the monitor the sitting height alone is not enough, so the trunk is a second measure.
        if(down>Math.Min(gap*.45,h*.4) && !(moving && anchored && hips<h*.09+.012))
            return Reading.Stop(Tr("Stand facing the camera"));
        // One raised knee with a cropped supporting leg is common when marching.
        // It cannot start a break, nor hold it open indefinitely.
        if(b.OnlyRaisedKnee && !(moving && anchored))return Reading.Stop(Tr("Stand on both feet for a second"));
        if(flicker || b.OnlyRaisedKnee)return Reading.Brief(flicker,b.OnlyRaisedKnee);
        return Reading.Clear;
    }
}
internal struct Reading {
    public string Reason;
    public bool CanRecover,IgnoreWidth;
    public bool Faint,SingleKnee,Low;
    public static Reading Clear=>new Reading{Reason=""};
    public static Reading Bend=>new Reading{Reason="",Low=true};
    public static Reading Stop(string s)=>new Reading{Reason=s};
    public static Reading Unclear(string s)=>new Reading{Reason=s,CanRecover=true};
    public static Reading Narrow=>new Reading{Reason=Tr("Turn to face the camera"),CanRecover=true,IgnoreWidth=true};
    public static Reading Brief(bool faint,bool knee)=>new Reading{Reason="",Faint=faint,SingleKnee=knee};
}

internal sealed class Sampler {
    readonly Queue<Body> samples=new Queue<Body>();
    const int Count=16;
    public int Filled=>samples.Count;
    public string Hint="";
    public void Clear(){samples.Clear();Hint="";}
    public bool Add(Body b,bool standing,Calibration cal){
        if(!b.Upper || (standing && (!b.GoodStandingView || b.Shoulder>cal.SitY-.09))) {
            Clear();
            Hint=!b.Upper?Tr("Face the camera and show both shoulders"):!b.GoodStandingView?Tr("Take a step back. Show your shoulders and hips"):Tr("Your shoulders have to be higher than when you sit");
            return false;
        }
        samples.Enqueue(b); if(samples.Count>Count) samples.Dequeue();
        if(samples.Count>4 && (samples.Max(v=>v.Shoulder)-samples.Min(v=>v.Shoulder)>.065 ||
             (standing && samples.Max(v=>v.Hip)-samples.Min(v=>v.Hip)>.085))) {
            Clear(); Hint=Tr("Hold a comfortable position for a couple of seconds");return false;
        }
        Hint=standing?Tr("Great, stand still"):Tr("Stay in your usual position");
        if(Filled<Count)return false;
        double med(Func<Body,double> f) => samples.Select(f).OrderBy(n=>n).ElementAt(Count/2);
        if(standing) {cal.StandY=med(v=>v.Shoulder);cal.StandHip=med(v=>v.Hip);cal.StandWidth=med(v=>v.Width);}
        else {cal.SitY=med(v=>v.Shoulder);cal.SitWidth=med(v=>v.Width);cal.Aspect=b.Aspect;}
        Clear();return true;
    }
}
internal sealed class Proof {
    public double Target;
    // Time spent in a bend is provisional. It disappears if the person does not straighten up.
    public double Seconds=>sure+bent;
    public bool Verified{get;private set;}
    internal Allow Allow;
    internal double Barrier=double.MaxValue;   // the movement in progress has to be finished standing
    internal const double BendLimit=5.6,KneeLimit=20;
    double sure,bent,low=-1;
    public bool Done=>Seconds>=Target;
    public string Message{get;private set;}=Tr("Stand in front of the camera");
    double last=-1, streak, solid=-1, clearLegs=-1;
    bool interrupted;
    int narrowFrames;
    public bool Advancing=>Verified && !interrupted && !Done;
    public Proof(double seconds){ Target=seconds; }
    public void Gap(string msg) { last=solid=clearLegs=low=-1;bent=streak=0;narrowFrames=0;Verified=interrupted=false;Message=msg; }
    // Before the session is changed: only confirmed seconds count.
    internal void Settle(){bent=0;low=-1;}
    public void Observe(double now,Calibration cal,Body b){
        if(Done)return;
        Watchdog(now);
        var reading=cal.ReadPose(b,Verified,Allow);
        // In the lowest point the head can cover a shoulder for a moment.
        if(low>=0 && reading.Reason!="" && reading.CanRecover && b.Glimpse)reading=Reading.Bend;
        // One bad frame in the middle of a movement does not count and does not stop anything.
        if(low>=0 && reading.Reason!="" && !b.Empty && now-last<=.5){interrupted=true;return;}
        if(reading.Low){
            double step=now-last;
            if(!Verified || last<0 || step<=0 || step>.68){Gap(Tr("Straighten up, facing the camera"));return;}
            if(low<0)low=last;
            if(now-low>BendLimit){Gap(Tr("Straighten up to continue"));return;}
            bent=Math.Max(bent,Math.Min(bent+step,Math.Min(Barrier,Target)-.02-sure));
            last=solid=clearLegs=now;narrowFrames=0;interrupted=false;Message=Tr("On your feet");
            return;
        }
        if((reading.Faint && (solid<0 || now-solid>((Allow&Allow.Steady)!=0?1.6:.95))) ||
           (reading.SingleKnee && (clearLegs<0 || now-clearLegs>((Allow&Allow.Knee)!=0?KneeLimit:1.05)))){
            Gap(Tr("Put both feet on the floor for a second"));return;
        }
        if(reading.CanRecover && Verified && now-last<=.50){
            bool bracket=(!interrupted || narrowFrames>0) && reading.IgnoreWidth && solid==last && clearLegs==last;
            narrowFrames=bracket?narrowFrames+1:0;
            interrupted=true;
            return;
        }
        if(narrowFrames>0 && narrowFrames<=2 && now-last<=.62 &&
           !reading.SingleKnee && !reading.Faint && reading.Reason=="")interrupted=false;
        narrowFrames=0;
        if(!reading.SingleKnee)clearLegs=now;
        Accept(now,reading.Reason,!reading.Faint);
    }
    public void Observe(double now,string reason){
        clearLegs=now;
        Accept(now,reason,true);
    }
    void Accept(double now,string reason,bool confident){
        if(Done)return;
        if(!string.IsNullOrEmpty(reason)){Gap(reason);return;}
        double delta=now-last;
        if(last<0 || delta>.68 || delta<=0) {streak=0;Verified=false;delta=0;}
        if(interrupted){delta=0;interrupted=false;}
        if(confident)solid=now;
        last=now;streak+=delta;
        if(bent>0){sure+=bent;bent=0;}
        low=-1;
        if(Verified) sure=Math.Min(Target, sure+delta);
        if(Target-sure<.000001)sure=Target;
        Verified=streak>=.76; Message=Verified ? Tr("On your feet") : Tr("Checking your position…");
    }
    public void Watchdog(double now){ if(last>=0 && now-last>.68) Gap(Tr("Waiting for the camera")); }
}
// From the public Windows SDK windows.ai.machinelearning.native.idl
[ComImport,Guid("c71e953f-37b4-4564-8658-d8396866db0d"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IThreads { void SetIntraOpNumThreadsOverride(uint n); }
[ComImport,Guid("5da37a26-0526-414b-91e4-2a0fa3ddba40"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface ISpin { void SetIntraOpThreadSpinning([MarshalAs(UnmanagedType.U1)]bool spin); }
internal sealed class PoseModel:IDisposable {
    LearningModelSession session;
    readonly int[] input=new int[192*192*3];
    readonly long[] shape={1,192,192,3};
    public PoseModel(){
        using(var mem=new InMemoryRandomAccessStream()){
            var to=mem.AsStreamForWrite();
            using(var zip=new GZipStream(Assets.Get("pose.bin"),CompressionMode.Decompress)) zip.CopyTo(to);
            to.Flush();mem.Seek(0);
            using(var model=LearningModel.LoadFromStream(RandomAccessStreamReference.CreateFromStream(mem))) {
                var opt=new LearningModelSessionOptions{CloseModelOnSessionCreation=true};
                if(((object)opt) is IThreads th) th.SetIntraOpNumThreadsOverride(1);
                if(((object)opt) is ISpin sp) sp.SetIntraOpThreadSpinning(false);
                session=new LearningModelSession(model,new LearningModelDevice(LearningModelDeviceKind.Cpu),opt);
            }
        }
    }
    public Body Predict(byte[] bgra,int w,int h){
        if(w<=0 || h<=0 || bgra.Length!=w*h*4)throw new ArgumentException(Tr("Frame size"));
        Array.Clear(input,0,input.Length);
        double scale=192.0/Math.Max(w,h);
        int width=(int)Math.Round(w*scale),height=(int)Math.Round(h*scale),left=(192-width)/2,top=(192-height)/2;
        for(int y=0;y<height;y++) {
            int row=Math.Min(h-1,(int)((y+.5)/scale))*w;
            int k=((top+y)*192+left)*3;
            for(int x=0;x<width;x++){
                int sx=Math.Min(w-1,(int)((x+.5)/scale));
                int p=(row+sx)*4;
                input[k++]=bgra[p+2];input[k++]=bgra[p+1];input[k++]=bgra[p];
            }
        }
        var binding=new LearningModelBinding(session);
        try {
            using(var tensor=TensorInt32Bit.CreateFromArray(shape,input)){
                binding.Bind("input",tensor);
                var result=session.Evaluate(binding,"pose");
                if(!result.Succeeded)throw new Exception(Tr("Recognition failed"));
                using(var output=(TensorFloat)result.Outputs["output_0"])
                    return Body.Read(output.GetAsVectorView().ToArray(),w,h);
            }
        }finally {binding.Clear();Array.Clear(input,0,input.Length);}
    }
    public void Dispose(){session?.Dispose();session=null;}
}
internal sealed class CameraInfo {
    public string Id,Name;
    public override string ToString()=>Name;
    internal static async Task<List<CameraInfo>> List(){
        var x=await DeviceInformation.FindAllAsync(DeviceClass.VideoCapture);
        return x.Where(d=>d.IsEnabled).Select(d=>new CameraInfo{Id=d.Id,Name=d.Name}).ToList();
    }
}
internal sealed class CameraRun {
    MediaCapture capture;MediaFrameReader reader;PoseModel model;
    readonly Action<Body,BitmapSource> push;
    readonly Action<string> trouble;
    readonly bool preview;
    readonly System.Windows.Threading.Dispatcher ui;
    readonly object sync=new object();
    Task worker=Task.CompletedTask;
    volatile bool closed;
    long nextTime,prevStamp=-1;
    byte[] buffer;
    int lastPixelSample;
    bool haveFrame;
    // A disconnected camera can send the exact same frame with changing timestamps.
    // No images are stored for comparison. A sparse brightness sample is kept only until close.
    internal static int FrameSample(byte[] pixels){
        int value=17;
        unchecked{
            for(int i=1;i<pixels.Length;i+=1012)value=value*31+pixels[i];
        }
        return value;
    }
    public CameraRun(bool previews,Action<Body,BitmapSource> received,Action<string> failed){
        push=received;trouble=failed;preview=previews;
        ui=System.Windows.Threading.Dispatcher.CurrentDispatcher;
    }
    public async Task Start(string id){
        var m=await Task.Run(()=>new PoseModel());
        if(closed){m.Dispose();return;}
        model=m;
        var cap=new MediaCapture();
        try {
            var init=new MediaCaptureInitializationSettings{StreamingCaptureMode=StreamingCaptureMode.Video,
                    MemoryPreference=MediaCaptureMemoryPreference.Cpu,SharingMode=MediaCaptureSharingMode.SharedReadOnly,
                    VideoDeviceId=id};
            await cap.InitializeAsync(init);
            if(closed){cap.Dispose();return;}
            var source=cap.FrameSources.Values.Where(f=>f.Info.SourceKind==MediaFrameSourceKind.Color)
                     .OrderBy(f=>f.Info.MediaStreamType==MediaStreamType.VideoPreview ? 0 : 1).FirstOrDefault();
            if(source==null)throw new Exception(Tr("No colour video stream"));
            // Some USB cameras only support native-size frames or their native format.
            for(int attempt=0;attempt<3;attempt++){
                if(closed){cap.Dispose();return;}
                MediaFrameReader r=null;
                try{
                    if(attempt==0){
                        var fmt=source.CurrentFormat.VideoFormat;
                        uint width=Math.Min(fmt.Width,640u);
                        uint height=(uint)Math.Round((double)width*fmt.Height/fmt.Width/2)*2;
                        r=await cap.CreateFrameReaderAsync(source,MediaEncodingSubtypes.Bgra8,new BitmapSize{Width=width,Height=height});
                    }else if(attempt==1)r=await cap.CreateFrameReaderAsync(source,MediaEncodingSubtypes.Bgra8);
                    else r=await cap.CreateFrameReaderAsync(source);
                    if(closed){r.Dispose();cap.Dispose();return;}
                    r.AcquisitionMode=MediaFrameReaderAcquisitionMode.Realtime;
                    r.FrameArrived+=OnFrame;
                    var status=await r.StartAsync();
                    if(!closed && status==MediaFrameReaderStartStatus.Success){capture=cap;reader=r;return;}
                }catch when(attempt<2){}
                catch { if(r!=null){r.FrameArrived-=OnFrame;r.Dispose();}throw; }
                if(r!=null){r.FrameArrived-=OnFrame;r.Dispose();}
            }
            throw new Exception(Tr("The camera is busy or not available"));
        }catch { cap.Dispose();throw; }
    }
    void OnFrame(MediaFrameReader source,MediaFrameArrivedEventArgs args){
        long now=Stopwatch.GetTimestamp();
        if(closed || now<Interlocked.Read(ref nextTime)) return;
        lock(sync){
            if(closed || !worker.IsCompleted || now<nextTime)return;
            Interlocked.Exchange(ref nextTime,now+Stopwatch.Frequency/6);
            try {
                using(var frame=source.TryAcquireLatestFrame()){
                    if(frame==null || frame.VideoMediaFrame==null)return;
                    if(frame.SystemRelativeTime.HasValue){
                        var t=frame.SystemRelativeTime.Value.Ticks;
                        if(t<=prevStamp)return;
                        prevStamp=t;
                    }
                    using(var raw=frame.VideoMediaFrame.SoftwareBitmap){
                        if(raw==null)return;
                        if(raw.BitmapPixelFormat==BitmapPixelFormat.Bgra8) Send(raw);
                        else using(var b=SoftwareBitmap.Convert(raw,BitmapPixelFormat.Bgra8,BitmapAlphaMode.Ignore)) Send(b);
                    }
                }
            }catch { Fail(Tr("No picture. Check the camera shutter and the camera access.")); }
        }
    }
    void Fail(string msg){ if(!closed)ui.BeginInvoke(new Action(()=>{if(!closed)trouble(msg);})); }
    void Send(SoftwareBitmap source){
        int w=source.PixelWidth,h=source.PixelHeight;
        if(buffer==null || buffer.Length!=checked(w*h*4))buffer=new byte[checked(w*h*4)];
        byte[] buf=buffer;
        source.CopyToBuffer(buf.AsBuffer());
        int fingerprint=FrameSample(buf);
        if(haveFrame && lastPixelSample==fingerprint){Array.Clear(buf,0,buf.Length);return;}
        haveFrame=true;lastPixelSample=fingerprint;
        long stamp=Stopwatch.GetTimestamp();
        worker=Task.Run(()=>{
            try{
                if(closed)return;
                Body body=model.Predict(buf,w,h);
                BitmapSource snap=null;
                if(preview) {
                    snap=BitmapSource.Create(w,h,96,96,PixelFormats.Bgr32,null,buf,w*4);
                    snap.Freeze();
                }
                if(!closed)ui.BeginInvoke(new Action(()=>{
                    if(!closed && (Stopwatch.GetTimestamp()-stamp)/(double)Stopwatch.Frequency<.65) push(body,snap);
                }));
            }catch{ Fail(Tr("The picture could not be processed. Please try again.")); }
            finally{Array.Clear(buf,0,buf.Length);}
        });
    }
    public async Task Close(){
        if(closed)return;closed=true;
        var local=reader;reader=null;
        if(local!=null){
            try {local.FrameArrived-=OnFrame; await local.StopAsync();}catch{}
            try {local.Dispose();}catch{}
        }
        try{capture?.Dispose();}catch{} capture=null;
        Task wait;lock(sync){wait=worker;}
        try{await wait;}catch{}
        buffer=null;lastPixelSample=0;
        try{model?.Dispose();}catch{}model=null;
    }
#if QA
    internal async Task Simulate(SoftwareBitmap source){
        if(model==null)model=await Task.Run(()=>new PoseModel());
        Send(source);await worker;
        await System.Windows.Threading.Dispatcher.Yield(System.Windows.Threading.DispatcherPriority.ApplicationIdle);
    }
#endif
}
}

