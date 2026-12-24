#if QA
using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using static Vstan.Ui;
namespace Vstan {
internal sealed partial class Shell {
    // Offline fixtures only. The drawn figure goes through the embedded ONNX model, not just through the
    // landmark classifier. Side views are left out: the user faces the camera, see BodyChecks.
    internal void FilmChecks(){
        using(var model=new PoseModel()){
            int failed=0;
            var front=new[]{"march","stride","sidestep","heels","sway","shoulders","chest","reach","hipside","balance","breath"};
            foreach(int crop in new[]{0,1,2}){
                int width=crop==0?480:640,height=crop==0?444:360,visible=crop==0?444:crop==1?360:515;
                var a=new Coach();
                var fig=new Viewbox{Height=visible,Child=a,Stretch=Stretch.Uniform,VerticalAlignment=VerticalAlignment.Top,HorizontalAlignment=HorizontalAlignment.Center};
                var canvas=Box(fig,Dark,0,0);canvas.ClipToBounds=true;
                var dim=new Size(width,height);
                canvas.Measure(dim);canvas.Arrange(new Rect(dim));canvas.UpdateLayout();
                var frame=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);
                var pixels=new byte[width*height*4];
                Body predict(){
                    canvas.UpdateLayout();frame.Clear();frame.Render(canvas);frame.CopyPixels(pixels,width*4,0);
                    return model.Predict(pixels,width,height);
                }
                a.Show(Motion.Ready,0);var home=predict();
                var cal=new Calibration{DeviceId="offline-test",Aspect=(double)width/height,StandWidth=home.Width,
                    SitWidth=2*home.Width,StandY=home.Shoulder,StandHip=home.Hip,SitY=home.Shoulder+.19};
                Console.WriteLine($"Scene {crop} shoulder {home.Shoulder:F3} hip {home.Hip:F3} width {home.Width:F3} ok {home.GoodStandingView}");
                if(!home.GoodStandingView || !cal.Valid())throw new Exception("Test view unsuitable "+crop);
                foreach(var id in front){
                    // The picture of this movement is drawn smaller, so it needs its own starting point.
                    var ex=Library.Get(id);var c=cal;
                    if(id=="reach"){a.Show(Motion.Reach,0);var b=predict();c=new Calibration{DeviceId="offline-test",Aspect=cal.Aspect,StandWidth=b.Width,SitWidth=2*b.Width,StandY=b.Shoulder,StandHip=b.Hip,SitY=b.Shoulder+.19};
                        if(!b.GoodStandingView || !c.Valid() || b.Height<.21){Console.WriteLine("  "+id+" skipped, the figure is too small in this frame");continue;}}
                    var s=new Session();s.Blocks.Add(Block.Standing(ex,ex.Seconds));var f=new Flow(s);double now=0;
                    a.Show(id=="reach"?Motion.Reach:Motion.Ready,0);var calm=predict();
                    for(int i=0;i<6;i++)f.Observe(now+=.2,c,calm);
                    int stops=0,strict=0,n=0;bool ok=f.Confirmed;
                    while(!f.Finished && n++<ex.Seconds*7){
                        // A person keeps moving during a pause, so the film runs by the clock.
                        a.Show(ex.Motion,n*.2,false,f.Step.Side);var pose=predict();if(c.Classify(pose)!="")strict++;
                        f.Observe(now+=.2,c,pose);
                        if(ok && !f.Finished && !f.Confirmed){stops++;if(stops<3)Console.WriteLine($"   {id} at {f.In:F1}: {f.Proof.Message} s={pose.Shoulder-c.StandY:F3} h={pose.Hip-c.StandHip:F3} w={pose.Width/c.StandWidth:F2} conf "+string.Join(" ",new[]{5,6,11,12}.Select(k=>pose.Points[3*k+2].ToString("F2"))));}
                        ok=f.Finished||f.Confirmed;
                    }
                    Console.WriteLine($"  {id,-10} frames {n}  outside the strict pose {strict}  pauses {stops}  finished {f.Finished}");
                    if(!f.Finished || stops>1 || n>ex.Seconds*6+14)failed++;
                }
                var blank=model.Predict(new byte[pixels.Length],width,height);
                Yes(!blank.Upper && !string.IsNullOrEmpty(cal.Classify(blank)),"Dark frame ignored after moving video");
                frame.Clear();
            }
            Yes(failed==0,"WinML follows the drawn movements in three framings");
        }
    }
}
}
#endif
