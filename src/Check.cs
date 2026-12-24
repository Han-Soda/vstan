#if QA
using System;
using System.IO;
using System.Linq;
using System.Windows.Media.Imaging;
using System.Windows.Media;
using System.Threading;
using System.Diagnostics;
namespace Vstan {
internal static partial class Check {
    [STAThread] public static int Main(string[] args){WebParts.Attach();Console.OutputEncoding=System.Text.Encoding.UTF8;return Start(args);}
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    static int Start(string[] args){
        try {
            if(args.Length>0 && args[0]=="pose") TestPose(args.Skip(1).ToArray());
            else Others(args);
            return 0;
        }catch(Exception e){Console.WriteLine(e);return 1;}
    }
    static partial void Others(string[] args);
    static void TestPose(string[] files){
        using(var model=new PoseModel()){
            var black=new byte[320*180*4];
            var b=model.Predict(black,320,180);
            if(b.GoodStandingView || b.Upper)throw new Exception("Black accepted");
            Console.WriteLine("Dark / closed lens rejected");
            foreach(string file in files){
                var frame = BitmapFrame.Create(new Uri(Path.GetFullPath(file)));
                var bmp = new FormatConvertedBitmap(frame,PixelFormats.Bgr32,null,0);
                int w=bmp.PixelWidth,h=bmp.PixelHeight;var buf=new byte[w*h*4];bmp.CopyPixels(buf,w*4,0);
                b=model.Predict(buf,w,h);
                Console.WriteLine($"{file} view={b.GoodStandingView} upper={b.Upper} pelvis={b.Pelvis} shoulder={b.Shoulder:F2} hip={b.Hip:F2} width={b.Width:F2} folded={b.Folded}");
                foreach(int i in new[]{0,5,6,11,12,13,14}) Console.Write($" {i}={b.Points[i*3]:F2}/{b.Points[i*3+2]:F2}");
                Console.WriteLine();
            }
            var st=Stopwatch.StartNew();
            var proc=Process.GetCurrentProcess();var cpu=proc.TotalProcessorTime;
            for(int i=0;i<20;i++){model.Predict(black,320,180);Thread.Sleep(160);}
            double pct=100*(proc.TotalProcessorTime-cpu).TotalMilliseconds/st.ElapsedMilliseconds/Environment.ProcessorCount;
            Console.WriteLine($"Active CPU {pct:F1}% memory {proc.WorkingSet64/1048576} MB.");
        }
    }
}
}
#endif
